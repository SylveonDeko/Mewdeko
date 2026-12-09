using System.Threading;
using DataModel;
using Discord.Interactions;
using Lavalink4NET;
using Lavalink4NET.DiscordNet;
using Lavalink4NET.Players;
using Mewdeko.Common.Attributes.InteractionCommands;
using Mewdeko.Modules.Music.Common;
using Mewdeko.Modules.Music.CustomPlayer;
using Mewdeko.Modules.Music.Services;

namespace Mewdeko.Modules.Music;

public partial class SlashMusic
{
    /// <summary>
    ///     Slash commands for the music channel, music link conversion and the DJ role.
    /// </summary>
    [Group("settings", "Music channel, link conversion and DJ role")]
    public class MusicSettingsCommands(
        IAudioService service,
        IDataCache cache,
        GuildSettingsService guildSettingsService,
        MusicLinkService musicLinkService) : MewdekoSlashSubmodule
    {
        /// <summary>
        ///     Displays the guild's current music settings.
        /// </summary>
        [SlashCommand("show", "Displays the current music settings")]
        [RequireContext(ContextType.Guild)]
        [CheckPermissions]
        public async Task MusicSettings()
        {
            var (player, result) = await GetPlayerAsync(false);
            if (result is not null)
            {
                var components = new ComponentBuilderV2()
                    .WithContainer([
                        new TextDisplayBuilder($"# {Strings.MusicPlayerError(ctx.Guild.Id)}")
                    ], Mewdeko.ErrorColor)
                    .WithSeparator()
                    .WithContainer(new TextDisplayBuilder(result));

                await Context.Channel.SendMessageAsync(components: components.Build(),
                    flags: MessageFlags.ComponentsV2, allowedMentions: AllowedMentions.None).ConfigureAwait(false);
                return;
            }

            var volume = await player.GetVolume();
            var autoplay = await player.GetAutoPlay();
            var repeat = await player.GetRepeatType();
            var musicChannel = await player.GetMusicChannel();

            var toSend = new EmbedBuilder()
                .WithOkColor()
                .WithTitle(Strings.MusicSettings(ctx.Guild.Id))
                .WithDescription(
                    $"{(autoplay == 0 ? Strings.MusicsettingsAutoplayDisabled(ctx.Guild.Id) : Strings.MusicsettingsAutoplay(ctx.Guild.Id, autoplay))}\n" +
                    $"{Strings.MusicsettingsVolume(ctx.Guild.Id, volume)}\n" +
                    $"{Strings.MusicsettingsRepeat(ctx.Guild.Id, repeat)}\n" +
                    $"{(musicChannel == null ? Strings.UnsetMusicChannel(ctx.Guild.Id) : Strings.MusicsettingsChannel(ctx.Guild.Id, musicChannel.Id))}");

            await Context.Channel.SendMessageAsync(embed: toSend.Build()).ConfigureAwait(false);
        }

        /// <summary>
        ///     Sets the channel where music events will be sent.
        /// </summary>
        /// <param name="channel">The channel where music events will be sent.</param>
        [SlashCommand("channel", "Sets the channel where music events will be sent")]
        [RequireContext(ContextType.Guild)]
        [CheckPermissions]
        public async Task SetMusicChannel(ITextChannel channel = null)
        {
            var channelToUse = channel ?? Context.Channel;
            var (player, result) = await GetPlayerAsync(false);
            if (result is not null)
            {
                var components = new ComponentBuilderV2()
                    .WithContainer([
                        new TextDisplayBuilder($"# {Strings.MusicPlayerError(ctx.Guild.Id)}")
                    ], Mewdeko.ErrorColor)
                    .WithSeparator()
                    .WithContainer(new TextDisplayBuilder(result));

                await Context.Channel.SendMessageAsync(components: components.Build(),
                    flags: MessageFlags.ComponentsV2, allowedMentions: AllowedMentions.None).ConfigureAwait(false);
                return;
            }

            await player.SetMusicChannelAsync(channelToUse.Id).ConfigureAwait(false);
            await ReplyConfirmAsync(Strings.MusicChannelSet(ctx.Guild.Id, channelToUse.Id)).ConfigureAwait(false);
        }

        /// <summary>
        ///     Toggles automatic music link conversion for a channel. When enabled, any Apple Music,
        ///     Spotify, YouTube Music, or other supported music link posted in that channel gets a reply
        ///     embed with the track's title, artist, artwork, and equivalent links across providers.
        /// </summary>
        /// <param name="channel">The channel to toggle. Defaults to the current channel.</param>
        [SlashCommand("link-channel", "Toggles automatic music link conversion for a channel")]
        [RequireContext(ContextType.Guild)]
        [CheckPermissions]
        public async Task MusicLinkChannel(ITextChannel channel = null)
        {
            var channelToUse = channel ?? (ITextChannel)Context.Channel;
            var enabled = await musicLinkService.EnableChannelAsync(ctx.Guild.Id, channelToUse.Id);
            if (enabled)
            {
                await ReplyConfirmAsync(Strings.MusicLinkChannelOn(ctx.Guild.Id)).ConfigureAwait(false);
                return;
            }

            await musicLinkService.DisableChannelAsync(ctx.Guild.Id, channelToUse.Id);
            await ReplyConfirmAsync(Strings.MusicLinkChannelOff(ctx.Guild.Id)).ConfigureAwait(false);
        }

        /// <summary>
        ///     Lists the channels in this server where music link conversion is enabled.
        /// </summary>
        [SlashCommand("link-channels", "Lists channels with music link conversion enabled")]
        [RequireContext(ContextType.Guild)]
        [CheckPermissions]
        public async Task MusicLinkChannels()
        {
            var channelIds = await musicLinkService.GetChannelsAsync(ctx.Guild.Id);
            if (channelIds.Count == 0)
            {
                await ReplyConfirmAsync(Strings.MusicLinkChannelsNone(ctx.Guild.Id)).ConfigureAwait(false);
                return;
            }

            var mentions = string.Join('\n', channelIds.Select(id => $"<#{id}>"));
            await ReplyConfirmAsync(Strings.MusicLinkChannelsList(ctx.Guild.Id, mentions)).ConfigureAwait(false);
        }

        /// <summary>
        ///     Sets the DJ role for music commands that require elevated permissions.
        /// </summary>
        /// <param name="role">The role to set as DJ. If omitted, removes the DJ role.</param>
        [SlashCommand("dj-role", "Sets or removes the DJ role")]
        [RequireContext(ContextType.Guild)]
        [CheckPermissions]
        [SlashUserPerm(GuildPermission.ManageGuild)]
        public async Task SetDjRole([Summary("role", "The DJ role. Omit to remove it")] IRole? role = null)
        {
            var settings = await cache.GetMusicPlayerSettings(ctx.Guild.Id)
                           ?? new MusicPlayerSetting
                           {
                               GuildId = ctx.Guild.Id
                           };

            settings.DjRoleId = role?.Id;
            await cache.SetMusicPlayerSettings(ctx.Guild.Id, settings);

            if (role == null)
                await ReplyConfirmAsync(Strings.MusicDjRoleRemoved(ctx.Guild.Id)).ConfigureAwait(false);
            else
                await ReplyConfirmAsync(Strings.MusicDjRoleSet(ctx.Guild.Id, role.Name)).ConfigureAwait(false);
        }

        private async ValueTask<(MewdekoPlayer, string?)> GetPlayerAsync(bool connectToVoiceChannel = true)
        {
            try
            {
                var channelBehavior = connectToVoiceChannel
                    ? PlayerChannelBehavior.Join
                    : PlayerChannelBehavior.None;

                var retrieveOptions = new PlayerRetrieveOptions(channelBehavior);

                var options = new MewdekoPlayerOptions
                {
                    Channel = Context.Channel as ITextChannel
                };

                var result = await service.Players
                    .RetrieveAsync<MewdekoPlayer, MewdekoPlayerOptions>(Context, CreatePlayerAsync, options,
                        retrieveOptions)
                    .ConfigureAwait(false);

                if (result.IsSuccess && result.Player is not null)
                {
                    await result.Player.SetVolumeAsync(await result.Player.GetVolume() / 100f).ConfigureAwait(false);
                    return (result.Player, null);
                }

                var errorMessage = result.Status switch
                {
                    PlayerRetrieveStatus.UserNotInVoiceChannel => Strings.MusicNotInChannel(ctx.Guild.Id),
                    PlayerRetrieveStatus.BotNotConnected => Strings.MusicBotNotConnect(ctx.Guild.Id,
                        await guildSettingsService.GetPrefix(Context.Guild)),
                    PlayerRetrieveStatus.VoiceChannelMismatch => Strings.MusicVoiceChannelMismatch(ctx.Guild.Id),
                    PlayerRetrieveStatus.Success => null,
                    PlayerRetrieveStatus.UserInSameVoiceChannel => null,
                    PlayerRetrieveStatus.PreconditionFailed => null,
                    _ => throw new ArgumentOutOfRangeException()
                };
                return (null, errorMessage);
            }
            catch (TimeoutException)
            {
                return (null, Strings.MusicLavalinkDisconnected(ctx.Guild.Id));
            }
        }

        private static ValueTask<MewdekoPlayer> CreatePlayerAsync(
            IPlayerProperties<MewdekoPlayer, MewdekoPlayerOptions> properties,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(properties);

            return ValueTask.FromResult(new MewdekoPlayer(properties));
        }
    }
}
