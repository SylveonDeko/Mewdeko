using Discord.Interactions;
using Mewdeko.Common.Attributes.InteractionCommands;
using Mewdeko.Modules.RoleRequests.Common;
using Mewdeko.Modules.RoleRequests.Services;

namespace Mewdeko.Modules.Administration;

public partial class SlashRoleManagement
{
    /// <summary>
    ///     What to do with a role's extra keywords.
    /// </summary>
    public enum RoleKeywordAction
    {
        /// <summary>
        ///     Adds a keyword.
        /// </summary>
        [ChoiceDisplay("Add")]
        Add,

        /// <summary>
        ///     Removes a keyword.
        /// </summary>
        [ChoiceDisplay("Remove")]
        Remove,

        /// <summary>
        ///     Removes every keyword.
        /// </summary>
        [ChoiceDisplay("Clear")]
        Clear,

        /// <summary>
        ///     Lists the keywords.
        /// </summary>
        [ChoiceDisplay("List")]
        List
    }

    /// <summary>
    ///     Slash commands for role requests, plus the handlers for the buttons and menu on a reply.
    /// </summary>
    [Group("requests", "Offer a role when a member asks for it in chat")]
    public class SlashRoleRequests(RoleRequestAi assistant) : MewdekoSlashModuleBase<RoleRequestService>
    {
        /// <summary>
        ///     Turns role requests on or off.
        /// </summary>
        /// <param name="enabled">Whether role requests are on.</param>
        [SlashCommand("toggle", "Turns role requests on or off")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageRoles)]
        [CheckPermissions]
        public async Task Toggle(bool enabled)
        {
            await Service.UpdateAsync(ctx.Guild.Id, x => x.Enabled = enabled);
            await ConfirmAsync(enabled
                ? Strings.RolerequestToggleOn(ctx.Guild.Id)
                : Strings.RolerequestToggleOff(ctx.Guild.Id));
        }

        /// <summary>
        ///     Chooses whether the server's Anthropic model picks a role when a member describes one without naming it.
        /// </summary>
        /// <param name="enabled">Whether the assistant is used.</param>
        [SlashCommand("ai", "Uses your AI chat model to find a role from a description")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageRoles)]
        [CheckPermissions]
        public async Task Ai(bool enabled)
        {
            if (enabled && !await assistant.IsAvailableAsync(ctx.Guild.Id))
            {
                await ErrorAsync(Strings.RolerequestAiUnavailable(ctx.Guild.Id));
                return;
            }

            await Service.UpdateAsync(ctx.Guild.Id, x => x.UseAi = enabled);
            await ConfirmAsync(enabled
                ? Strings.RolerequestAiOn(ctx.Guild.Id)
                : Strings.RolerequestAiOff(ctx.Guild.Id));
        }

        /// <summary>
        ///     Chooses which kinds of roles members can ask for.
        /// </summary>
        /// <param name="selfAssignable">Whether self assignable roles can be requested.</param>
        /// <param name="roleMenus">Whether roles in active role menus can be requested.</param>
        /// <param name="reactionRoles">Whether reaction roles can be requested.</param>
        /// <param name="onboarding">Whether roles from server onboarding can be requested.</param>
        [SlashCommand("sources", "Chooses which kinds of roles members can ask for")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageRoles)]
        [CheckPermissions]
        public async Task Sources(
            [Summary("self-assignable", "Self assignable roles")]
            bool? selfAssignable = null,
            [Summary("role-menus", "Roles in active role menus")]
            bool? roleMenus = null,
            [Summary("reaction-roles", "Reaction roles")]
            bool? reactionRoles = null,
            [Summary("onboarding", "Roles from server onboarding")]
            bool? onboarding = null)
        {
            var saved = await Service.UpdateAsync(ctx.Guild.Id, x =>
            {
                x.UseSelfAssignable = selfAssignable ?? x.UseSelfAssignable;
                x.UseRoleMenus = roleMenus ?? x.UseRoleMenus;
                x.UseReactionRoles = reactionRoles ?? x.UseReactionRoles;
                x.UseOnboarding = onboarding ?? x.UseOnboarding;
            });

            await ConfirmAsync(Strings.RolerequestSources(ctx.Guild.Id, OnOff(saved.UseSelfAssignable),
                OnOff(saved.UseRoleMenus), OnOff(saved.UseReactionRoles), OnOff(saved.UseOnboarding)));
        }

        /// <summary>
        ///     Chooses whether the bot listens for requests in a channel.
        /// </summary>
        /// <param name="channel">The channel.</param>
        /// <param name="listen">Whether the bot listens there.</param>
        [SlashCommand("channel", "Chooses whether I listen for requests in a channel")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageRoles)]
        [CheckPermissions]
        public async Task Channel(ITextChannel channel, bool listen = true)
        {
            await Service.UpdateAsync(ctx.Guild.Id, x =>
            {
                var ids = RoleRequestRules.ParseIds(x.ChannelIds);
                if (listen)
                    ids.Add(channel.Id);
                else
                    ids.Remove(channel.Id);
                x.ChannelIds = RoleRequestRules.JoinIds(ids);
            });

            await ConfirmAsync(listen
                ? Strings.RolerequestChannelAdded(ctx.Guild.Id, channel.Mention)
                : Strings.RolerequestChannelRemoved(ctx.Guild.Id, channel.Mention));
        }

        /// <summary>
        ///     Chooses the staff channel that receives members' ideas for new roles.
        /// </summary>
        /// <param name="channel">The staff channel, or nothing to stop taking ideas.</param>
        [SlashCommand("ideas", "Chooses the staff channel for members' new role ideas")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageRoles)]
        [CheckPermissions]
        public async Task Ideas(
            [Summary("channel", "The staff channel, or leave empty to stop taking ideas")]
            ITextChannel? channel = null)
        {
            await Service.UpdateAsync(ctx.Guild.Id, x => x.IdeaChannelId = channel?.Id);

            await ConfirmAsync(channel is null
                ? Strings.RolerequestIdeasOff(ctx.Guild.Id)
                : Strings.RolerequestIdeasChannel(ctx.Guild.Id, channel.Mention));
        }

        /// <summary>
        ///     Sets how often the bot answers.
        /// </summary>
        /// <param name="cooldown">Seconds a member waits between replies.</param>
        /// <param name="channelCap">The most replies a channel gets per minute.</param>
        /// <param name="backoff">Requests in two minutes that make me ignore a member for a while, 0 for never.</param>
        /// <param name="deleteAfter">Seconds before a reply deletes itself, 0 to keep it.</param>
        /// <param name="minimumAge">Minutes a member must have been in the server before I answer them.</param>
        [SlashCommand("limits", "Sets how often I answer")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageRoles)]
        [CheckPermissions]
        public async Task Limits(
            [Summary("cooldown", "Seconds a member waits between replies")] [MinValue(0)] [MaxValue(3600)]
            int? cooldown = null,
            [Summary("channel-cap", "Most replies a channel gets per minute, 0 for no cap")] [MinValue(0)] [MaxValue(60)]
            int? channelCap = null,
            [Summary("backoff", "Requests in two minutes that make me ignore a member, 0 for never")] [MinValue(0)] [MaxValue(20)]
            int? backoff = null,
            [Summary("delete-after", "Seconds before a reply deletes itself, 0 to keep it")] [MinValue(0)] [MaxValue(3600)]
            int? deleteAfter = null,
            [Summary("minimum-age", "Minutes a member must have been in the server")] [MinValue(0)] [MaxValue(43200)]
            int? minimumAge = null)
        {
            var saved = await Service.UpdateAsync(ctx.Guild.Id, x =>
            {
                x.CooldownSeconds = cooldown ?? x.CooldownSeconds;
                x.ChannelCapPerMinute = channelCap ?? x.ChannelCapPerMinute;
                x.BackoffThreshold = backoff ?? x.BackoffThreshold;
                x.DeleteAfterSeconds = deleteAfter ?? x.DeleteAfterSeconds;
                x.MinMemberAgeMinutes = minimumAge ?? x.MinMemberAgeMinutes;
            });

            await ConfirmAsync(LimitsText(saved));
        }

        /// <summary>
        ///     Adds, removes or lists the extra words that also match a role.
        /// </summary>
        /// <param name="role">The role.</param>
        /// <param name="action">What to do.</param>
        /// <param name="text">The keyword to add or remove.</param>
        [SlashCommand("keyword", "Adds, removes or lists the extra words that match a role")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageRoles)]
        [CheckPermissions]
        public async Task Keyword(IRole role, RoleKeywordAction action, string? text = null)
        {
            var all = await Service.GetKeywordsAsync(ctx.Guild.Id);
            var current = all.GetValueOrDefault(role.Id) ?? [];
            var name = Format.Bold(role.Name);

            switch (action)
            {
                case RoleKeywordAction.List:
                    await ConfirmAsync(current.Count == 0
                        ? Strings.RolerequestKeywordNone(ctx.Guild.Id, name)
                        : Strings.RolerequestKeywordList(ctx.Guild.Id, name, string.Join(", ", current)));
                    return;
                case RoleKeywordAction.Clear:
                    await Service.SetKeywordsAsync(ctx.Guild.Id, role.Id, []);
                    await ConfirmAsync(Strings.RolerequestKeywordCleared(ctx.Guild.Id, name));
                    return;
            }

            var cleaned = RoleRequestRules.CleanKeywords([text]).FirstOrDefault();
            if (cleaned is null)
            {
                await ErrorAsync(Strings.RolerequestKeywordInvalid(ctx.Guild.Id));
                return;
            }

            if (action == RoleKeywordAction.Add)
            {
                if (current.Count >= RoleRequestRules.MaxKeywordsPerRole && !current.Contains(cleaned))
                {
                    await ErrorAsync(Strings.RolerequestKeywordFull(ctx.Guild.Id, name));
                    return;
                }

                await Service.SetKeywordsAsync(ctx.Guild.Id, role.Id, current.Append(cleaned));
                await ConfirmAsync(Strings.RolerequestKeywordAdded(ctx.Guild.Id, cleaned, name));
                return;
            }

            await Service.SetKeywordsAsync(ctx.Guild.Id, role.Id, current.Where(x => x != cleaned));
            await ConfirmAsync(Strings.RolerequestKeywordRemoved(ctx.Guild.Id, cleaned, name));
        }

        /// <summary>
        ///     Shows the current role request settings.
        /// </summary>
        [SlashCommand("show", "Shows the role request settings")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageRoles)]
        [CheckPermissions]
        public async Task Show()
        {
            var config = await Service.GetSettingsAsync(ctx.Guild.Id);
            var channels = RoleRequestRules.ParseIds(config.ChannelIds);
            var embed = new EmbedBuilder()
                .WithOkColor(ctx.Guild.Id)
                .WithTitle(Strings.RolerequestShowTitle(ctx.Guild.Id))
                .AddField(Strings.RolerequestShowStatus(ctx.Guild.Id), OnOff(config.Enabled), true)
                .AddField(Strings.RolerequestShowChannels(ctx.Guild.Id),
                    channels.Count == 0
                        ? Strings.RolerequestShowNoChannels(ctx.Guild.Id)
                        : string.Join(" ", channels.Select(MentionUtils.MentionChannel)))
                .AddField(Strings.RolerequestShowSources(ctx.Guild.Id),
                    Strings.RolerequestSources(ctx.Guild.Id, OnOff(config.UseSelfAssignable),
                        OnOff(config.UseRoleMenus), OnOff(config.UseReactionRoles), OnOff(config.UseOnboarding)))
                .AddField(Strings.RolerequestShowLimits(ctx.Guild.Id), LimitsText(config))
                .AddField(Strings.RolerequestShowIdeas(ctx.Guild.Id),
                    config.IdeaChannelId is { } ideas
                        ? MentionUtils.MentionChannel(ideas)
                        : Strings.RolerequestOffWord(ctx.Guild.Id), true)
                .AddField(Strings.RolerequestShowAi(ctx.Guild.Id), OnOff(config.UseAi), true);
            await RespondAsync(embed: embed.Build(), ephemeral: true);
        }

        /// <summary>
        ///     Handles a press on an offer button.
        /// </summary>
        /// <param name="action">"a" to add or "r" to remove.</param>
        /// <param name="userId">The member who asked.</param>
        /// <param name="roleId">The role.</param>
        /// <param name="expiry">When the button lapses.</param>
        [ComponentInteraction(RoleRequestIds.ButtonPattern, true)]
        [RequireContext(ContextType.Guild)]
        public async Task HandleButton(string action, string userId, string roleId, string expiry)
        {
            await Service.HandleButtonAsync((SocketMessageComponent)ctx.Interaction, action, userId, roleId, expiry);
        }

        /// <summary>
        ///     Handles a pick on the offer select menu.
        /// </summary>
        /// <param name="userId">The member who asked.</param>
        /// <param name="expiry">When the menu lapses.</param>
        [ComponentInteraction(RoleRequestIds.SelectPattern, true)]
        [RequireContext(ContextType.Guild)]
        public async Task HandleSelect(string userId, string expiry)
        {
            await Service.HandleSelectAsync((SocketMessageComponent)ctx.Interaction, userId, expiry);
        }

        private string OnOff(bool value)
        {
            return value ? Strings.RolerequestOn(ctx.Guild.Id) : Strings.RolerequestOffWord(ctx.Guild.Id);
        }

        private string LimitsText(DataModel.RoleRequestSetting setting)
        {
            return Strings.RolerequestLimits(ctx.Guild.Id, setting.CooldownSeconds, setting.ChannelCapPerMinute,
                setting.BackoffThreshold, setting.DeleteAfterSeconds, setting.MinMemberAgeMinutes);
        }
    }
}
