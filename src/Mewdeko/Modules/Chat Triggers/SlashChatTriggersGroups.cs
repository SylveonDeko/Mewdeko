using System.IO;
using System.Net.Http;
using System.Text;
using Discord.Interactions;
using Fergun.Interactive;
using Fergun.Interactive.Pagination;
using Mewdeko.Common.Attributes.InteractionCommands;
using Mewdeko.Common.Autocompleters;
using Mewdeko.Common.Configs;
using Mewdeko.Modules.Chat_Triggers.Common;
using Mewdeko.Modules.Chat_Triggers.Services;

namespace Mewdeko.Modules.Chat_Triggers;

public partial class SlashChatTriggers
{
    /// <summary>
    ///     Commands for exporting and importing chat triggers and sharing them with other servers.
    /// </summary>
    /// <param name="clientFactory">The http client factory used to download attachments.</param>
    [Group("transfer", "Export, import and share chat triggers")]
    public class Transfer(IHttpClientFactory clientFactory) : MewdekoSlashSubmodule<ChatTriggersService>
    {
        /// <summary>
        ///     Exports Chat Triggers into a .yml file.
        /// </summary>
        /// <example>/triggers transfer export</example>
        [SlashCommand("export", "Exports Chat Triggers into a .yml file.")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        public async Task CtsExport()
        {
            await DeferAsync().ConfigureAwait(false);

            var serialized = await Service.ExportCrs(ctx.Guild?.Id);
            var stream = await serialized.ToStream().ConfigureAwait(false);
            await using var _ = stream.ConfigureAwait(false);
            await FollowupWithFileAsync(stream, "cts-export.yml").ConfigureAwait(false);

            await FollowupWithTriggerStatus().ConfigureAwait(false);
        }

        /// <summary>
        ///     Imports Chat Triggers from a .yml file.
        /// </summary>
        /// <param name="file">The yml file to import.</param>
        /// <example>/triggers transfer import</example>
        [SlashCommand("import", "Imports Chat Triggers from a .yml file.")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        public async Task CtsImport(IAttachment file)
        {
            await DeferAsync().ConfigureAwait(false);

            using var client = clientFactory.CreateClient();
            var content = await client.GetStringAsync(file.Url).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(content))
            {
                await FollowupAsync(Strings.ExprImportNoInput(ctx.Guild.Id)).ConfigureAwait(false);
                await FollowupWithTriggerStatus().ConfigureAwait(false);
                return;
            }

            var succ = await Service.ImportCrsAsync(ctx.User as IGuildUser, content).ConfigureAwait(false);
            if (!succ)
            {
                await FollowupAsync(Strings.ExprImportInvalidData(ctx.Guild.Id)).ConfigureAwait(false);
                await FollowupWithTriggerStatus().ConfigureAwait(false);
                return;
            }

            await FollowupAsync(Strings.ExprImportSuccess(ctx.Guild.Id)).ConfigureAwait(false);
            await FollowupWithTriggerStatus().ConfigureAwait(false);
        }

        /// <summary>
        ///     Turns a chat trigger into a code another server can import.
        /// </summary>
        /// <param name="id">The ID of the chat trigger.</param>
        [SlashCommand("share", "Turns a trigger into a code another server can import")]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        [RequireContext(ContextType.Guild)]
        public async Task CtShare(
            [Summary("id", "The chat trigger's id")] [Autocomplete(typeof(ChatTriggerAutocompleter))]
            int id)
        {
            var ct = await Service.GetChatTriggers(ctx.Guild.Id, id).ConfigureAwait(false);
            if (ct is null)
            {
                await ReplyErrorAsync(Strings.NoFoundId(ctx.Guild.Id)).ConfigureAwait(false);
                return;
            }

            var code = Service.CreateShareCode(ct);
            if (code.Length <= 1900)
            {
                await RespondAsync($"{Strings.CtShareReady(ctx.Guild.Id)}\n{Format.Code(code)}",
                    allowedMentions: AllowedMentions.None).ConfigureAwait(false);
                return;
            }

            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(code));
            await RespondWithFileAsync(stream, $"trigger-{id}-share.txt", Strings.CtShareReady(ctx.Guild.Id))
                .ConfigureAwait(false);
        }

        /// <summary>
        ///     Imports a chat trigger from a share code.
        /// </summary>
        /// <param name="code">The share code.</param>
        /// <param name="file">A file holding the share code, for codes too long to paste.</param>
        [SlashCommand("share-import", "Imports a trigger from a share code")]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        [RequireContext(ContextType.Guild)]
        public async Task CtShareImport(
            [Summary("code", "The share code")] string? code = null,
            [Summary("file", "A file holding the share code")]
            IAttachment? file = null)
        {
            await DeferAsync().ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(code) && file is not null)
            {
                using var client = clientFactory.CreateClient();
                code = await client.GetStringAsync(file.Url).ConfigureAwait(false);
            }

            code = code?.Trim().Trim('`');
            if (string.IsNullOrWhiteSpace(code))
            {
                await FollowupAsync(Strings.ExprImportNoInput(ctx.Guild.Id)).ConfigureAwait(false);
                return;
            }

            var imported = await Service.ImportShareCodeAsync((IGuildUser)ctx.User, code).ConfigureAwait(false);
            await FollowupAsync(imported
                    ? Strings.ExprImportSuccess(ctx.Guild.Id)
                    : Strings.ExprImportInvalidData(ctx.Guild.Id))
                .ConfigureAwait(false);
            await FollowupWithTriggerStatus().ConfigureAwait(false);
        }

        /// <summary>
        ///     Follows up with trigger status by checking for errors.
        /// </summary>
        private async Task FollowupWithTriggerStatus()
        {
            var errors = await Service.GetAcctErrors(ctx.Guild?.Id);
            if (!(errors?.Any() ?? false))
                return;
            var embed = new EmbedBuilder()
                .WithTitle(Strings.CtInteractionErrorsTitle(ctx.Guild.Id))
                .WithDescription(Strings.CtInteractionErrorsDesc(ctx.Guild.Id))
                .WithErrorColor();
            await ctx.Interaction.FollowupAsync(embed: embed.Build(), ephemeral: true).ConfigureAwait(false);
        }
    }

    /// <summary>
    ///     Commands for setting the prefix a chat trigger needs.
    /// </summary>
    [Group("prefix", "Set the prefix a chat trigger needs")]
    public class Prefix : MewdekoSlashSubmodule<ChatTriggersService>
    {
        /// <summary>
        ///     Sets the type of prefix this chat trigger will use.
        /// </summary>
        /// <param name="id">The chat trigger's id.</param>
        /// <param name="type">The type of prefix to use. <see cref="RequirePrefixType" /></param>
        /// <example>/triggers prefix type 9987 Guild</example>
        [SlashCommand("type", "Sets the type of prefix this chat trigger will use")]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        public async Task CtPrefixType
        (
            [Summary("id", "The chat trigger's id.")] [Autocomplete(typeof(ChatTriggerAutocompleter))]
            int id,
            [Summary("type", "The type of prefix to use.")]
            RequirePrefixType type
        )
        {
            var res = await Service.SetPrefixType(ctx.Guild?.Id, id, type).ConfigureAwait(false);

            if (res is null)
            {
                await ReplyErrorAsync(Strings.NoFoundId(ctx.Guild.Id)).ConfigureAwait(false);
            }
            else
            {
                await RespondAsync(
                        embed: Service.GetEmbed(res, ctx.Guild?.Id, Strings.EditedChatTrig(ctx.Guild.Id)).Build())
                    .ConfigureAwait(false);
            }
        }

        /// <summary>
        ///     Sets the prefix for a chat trigger when the prefix type is custom.
        /// </summary>
        /// <param name="id">The chat trigger's id.</param>
        /// <param name="prefix">The prefix to use when the prefix type is custom.</param>
        /// <example>/triggers prefix set 9987 !</example>
        [SlashCommand("set", "Sets prefix this chat trigger when prefix type is custom")]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        public async Task CtPrefix
        (
            [Summary("id", "The chat trigger's id.")] [Autocomplete(typeof(ChatTriggerAutocompleter))]
            int id,
            [Summary("prefix", "The prefix to use when prefix type is custom")]
            string prefix)
        {
            var res = await Service.SetPrefix(ctx.Guild?.Id, id, prefix).ConfigureAwait(false);

            if (res is null)
            {
                await ReplyErrorAsync(Strings.NoFoundId(ctx.Guild.Id)).ConfigureAwait(false);
            }
            else
            {
                await RespondAsync(
                        embed: Service.GetEmbed(res, ctx.Guild?.Id, Strings.EditedChatTrig(ctx.Guild.Id)).Build())
                    .ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    ///     Commands for listing and inspecting chat triggers.
    /// </summary>
    /// <param name="interactivity">The interactive service used for paginated lists.</param>
    /// <param name="config">The bot configuration.</param>
    [Group("view", "List and inspect chat triggers")]
    public class View(InteractiveService interactivity, BotConfig config)
        : MewdekoSlashSubmodule<ChatTriggersService>
    {
        /// <summary>
        ///     Lists chat triggers.
        /// </summary>
        /// <example>/triggers view list</example>
        [SlashCommand("list", "List chat triggers.")]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        public async Task ListChatTriggers()
        {
            var chatTriggers = await Service.GetChatTriggersFor(ctx.Guild?.Id);

            var paginator = new LazyPaginatorBuilder()
                .AddUser(ctx.User)
                .WithPageFactory(PageFactory)
                .WithFooter(PaginatorFooter.PageNumber | PaginatorFooter.Users)
                .WithMaxPageIndex(chatTriggers.Length / 20)
                .WithDefaultEmotes()
                .WithActionOnCancellation(ActionOnStop.DeleteMessage)
                .Build();

            await interactivity
                .SendPaginatorAsync(paginator, ctx.Interaction as SocketInteraction, TimeSpan.FromMinutes(60))
                .ConfigureAwait(false);

            async Task<PageBuilder> PageFactory(int page)
            {
                await Task.CompletedTask.ConfigureAwait(false);
                return new PageBuilder().WithColor(Mewdeko.OkColor).WithTitle(Strings.ChatTriggers(ctx.Guild.Id))
                    .WithDescription(string.Join("\n",
                        chatTriggers.OrderBy(cr => cr.Trigger).Skip(page * 20)
                            .Take(20).Select(cr =>
                            {
                                var str = $"`#{cr.Id}` {cr.Trigger}";
                                if (cr.AutoDeleteTrigger)
                                    str = $"🗑{str}";
                                if (cr.DmResponse)
                                    str = $"📪{str}";
                                var reactions = cr.GetReactions();
                                if (reactions.Length > 0)
                                {
                                    str =
                                        $"{str} // {string.Join(" ", reactions)}";
                                }

                                return str;
                            })));
            }

            await FollowupWithTriggerStatus().ConfigureAwait(false);
        }

        /// <summary>
        ///     Lists chat triggers grouped by trigger.
        /// </summary>
        /// <example>/triggers view group</example>
        [SlashCommand("group", "List chat triggers..")]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        public async Task ListChatTriggersGroup()
        {
            var chatTriggers = await Service.GetChatTriggersFor(ctx.Guild?.Id);

            if (!chatTriggers.Any())
            {
                await ctx.Interaction.SendErrorAsync(Strings.NoFound(ctx.Guild.Id), config).ConfigureAwait(false);
            }
            else
            {
                var ordered = chatTriggers
                    .GroupBy(ct => ct.Trigger)
                    .OrderBy(ct => ct.Key)
                    .ToList();

                var paginator = new LazyPaginatorBuilder()
                    .AddUser(ctx.User)
                    .WithPageFactory(PageFactory)
                    .WithFooter(PaginatorFooter.PageNumber | PaginatorFooter.Users)
                    .WithMaxPageIndex(chatTriggers.Length / 20)
                    .WithDefaultEmotes()
                    .WithActionOnCancellation(ActionOnStop.DeleteMessage)
                    .Build();

                await interactivity
                    .SendPaginatorAsync(paginator, Context.Interaction as SocketInteraction, TimeSpan.FromMinutes(60))
                    .ConfigureAwait(false);

                async Task<PageBuilder> PageFactory(int page)
                {
                    await Task.CompletedTask.ConfigureAwait(false);
                    return new PageBuilder().WithColor(Mewdeko.OkColor).WithTitle(Strings.Name(ctx.Guild.Id))
                        .WithDescription(string.Join("\r\n",
                            ordered.Skip(page * 20).Take(20).Select(ct =>
                                $"**{ct.Key.Trim().ToLowerInvariant()}** `x{ct.Count()}`")));
                }
            }

            await FollowupWithTriggerStatus().ConfigureAwait(false);
        }

        /// <summary>
        ///     Shows the response of a chat trigger.
        /// </summary>
        /// <param name="id">The chat trigger's id.</param>
        /// <example>/triggers view show 9987</example>
        [SlashCommand("show", "Shows the response of a chat trigger.")]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        public async Task ShowChatTrigger(
            [Summary("id", "The chat trigger's id")] [Autocomplete(typeof(ChatTriggerAutocompleter))]
            int id)
        {
            var found = await Service.GetChatTriggers(ctx.Guild?.Id, id);

            if (found == null)
                await ctx.Interaction.SendErrorAsync(Strings.NoFoundId(ctx.Guild.Id), config).ConfigureAwait(false);
            else
                await ctx.Interaction.RespondAsync(embed: Service.GetEmbed(found, ctx.Guild?.Id).Build())
                    .ConfigureAwait(false);

            await FollowupWithTriggerStatus().ConfigureAwait(false);
        }

        /// <summary>
        ///     Shows the source text of a chat trigger's responses in a code block.
        /// </summary>
        /// <param name="id">The ID of the chat trigger.</param>
        [SlashCommand("raw", "Shows a trigger's response source in a code block")]
        [CheckPermissions]
        [RequireContext(ContextType.Guild)]
        public async Task CtRaw(
            [Summary("id", "The chat trigger's id")] [Autocomplete(typeof(ChatTriggerAutocompleter))]
            int id)
        {
            var ct = await Service.GetChatTriggers(ctx.Guild.Id, id).ConfigureAwait(false);
            if (ct is null)
            {
                await ReplyErrorAsync(Strings.NoFoundId(ctx.Guild.Id)).ConfigureAwait(false);
                return;
            }

            if (!await Service.CanManageAsync((IGuildUser)ctx.User, ct).ConfigureAwait(false))
            {
                await ReplyErrorAsync(Strings.CtNotOwner(ctx.Guild.Id)).ConfigureAwait(false);
                return;
            }

            var raw = string.Join("\n-----\n", ct.GetResponses());
            if (raw.Length == 0)
            {
                await ReplyErrorAsync(Strings.CtRawEmpty(ctx.Guild.Id)).ConfigureAwait(false);
                return;
            }

            if (raw.Length <= 1900)
            {
                await RespondAsync(Format.Code(raw.Replace("```", "`​``")), ephemeral: true,
                    allowedMentions: AllowedMentions.None).ConfigureAwait(false);
                return;
            }

            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(raw));
            await RespondWithFileAsync(stream, $"trigger-{id}.txt", ephemeral: true).ConfigureAwait(false);
        }

        /// <summary>
        ///     Changes the valid types of the trigger.
        /// </summary>
        /// <param name="id">The chat trigger's id.</param>
        /// <param name="type">The type to enable/disable. <see cref="ChatTriggerType" /></param>
        /// <param name="enabled">Should the type be enabled?</param>
        /// <example>/triggers view types 9987 Message true</example>
        [SlashCommand("types", "Change the valid types of the trigger")]
        [SlashUserPerm(GuildPermission.Administrator)]
        [CheckPermissions]
        public async Task ChatTriggerValidType(
            [Summary("trigger", "The chat trigger to edit.")] [Autocomplete(typeof(ChatTriggerAutocompleter))]
            int id,
            [Summary("type", "The type to enable/disable.")]
            ChatTriggerType type,
            [Summary("enabled", "Should the type be enabled?")]
            bool enabled)
        {
            var res = await Service.SetValidTriggerType(ctx.Guild?.Id, id, type, enabled).ConfigureAwait(false);

            if (res is null)
            {
                await ReplyErrorAsync(Strings.NoFoundId(ctx.Guild.Id)).ConfigureAwait(false);
            }
            else
            {
                await RespondAsync(
                        embed: Service.GetEmbed(res, ctx.Guild?.Id, Strings.EditedChatTrig(ctx.Guild.Id)).Build())
                    .ConfigureAwait(false);
            }

            await FollowupWithTriggerStatus().ConfigureAwait(false);
        }

        /// <summary>
        ///     Follows up with trigger status by checking for errors.
        /// </summary>
        private async Task FollowupWithTriggerStatus()
        {
            var errors = await Service.GetAcctErrors(ctx.Guild?.Id);
            if (!(errors?.Any() ?? false))
                return;
            var embed = new EmbedBuilder()
                .WithTitle(Strings.CtInteractionErrorsTitle(ctx.Guild.Id))
                .WithDescription(Strings.CtInteractionErrorsDesc(ctx.Guild.Id))
                .WithErrorColor();
            await ctx.Interaction.FollowupAsync(embed: embed.Build(), ephemeral: true).ConfigureAwait(false);
        }
    }
}
