using System.Net.Http;
using Discord.Interactions;
using Mewdeko.Common.Attributes.InteractionCommands;
using Mewdeko.Common.Autocompleters;
using Mewdeko.Common.Modals;
using Mewdeko.Modules.Utility.Services;

namespace Mewdeko.Modules.Utility;

public partial class SlashUtility
{
    /// <summary>
    ///     Commands for configuring and managing AI functionality.
    /// </summary>
    [Group("ai", "Configure and manage AI settings")]
    public class AiSlashCommands(AiPrivacyService privacy, AiBlockService blocks) : MewdekoSlashSubmodule<AiService>
    {
        /// <summary>
        ///     Handles the button interaction for setting an AI API key, displaying a modal for secure input.
        /// </summary>
        /// <returns>A task representing the modal response operation.</returns>
        [ComponentInteraction("setaikey", true)]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.Administrator)]
        public Task AiKeyButton()
        {
            return RespondWithModalAsync<AiKeyModal>("aikeymodal");
        }

        /// <summary>
        ///     Processes the submitted AI API key from the modal and updates the configuration.
        /// </summary>
        /// <param name="modal">The modal containing the submitted API key.</param>
        /// <returns>A task representing the asynchronous configuration update operation.</returns>
        [ModalInteraction("aikeymodal", true)]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.Administrator)]
        public async Task AiKeyModal(AiKeyModal modal)
        {
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);
            config.ApiKey = modal.ApiKey;
            await Service.UpdateConfig(config);

            await ctx.Interaction.SendConfirmAsync(Strings.AiApiKeyUpdated(ctx.Guild.Id, config.Provider));
        }

        /// <summary>
        ///     Configures AI functionality for a specific channel.
        /// </summary>
        /// <param name="channel">The channel to configure AI for. Defaults to current channel if not specified.</param>
        /// <param name="enabled">Whether to enable or disable AI in the channel.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("channel", "Configure AI for a channel")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageGuild)]
        public async Task AiChannel(ITextChannel? channel = null, bool enabled = true)
        {
            channel ??= (ITextChannel)ctx.Channel;
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);

            config.Enabled = enabled;
            config.ChannelId = channel.Id;
            await Service.UpdateConfig(config);

            await ctx.Interaction.RespondAsync(embed: new EmbedBuilder()
                .WithOkColor()
                .WithDescription(Strings.AiConfigUpdated(ctx.Guild.Id, channel.Mention))
                .Build());
        }

        /// <summary>
        ///     Sets or lists available AI models for a provider.
        /// </summary>
        /// <param name="provider">The AI provider to use.</param>
        /// <param name="model">The model ID to set. If null, lists available models.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("model", "Set the AI provider and model")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageGuild)]
        public async Task AiModel(
            AiService.AiProvider provider,
            [Autocomplete(typeof(AiModelAutoCompleter))]
            string? model = null)
        {
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);
            if (string.IsNullOrEmpty(config.ApiKey))
            {
                await ctx.Interaction.SendErrorAsync(Strings.AiNoApiKey(ctx.Guild.Id, provider), Config);
                return;
            }

            var models = await Service.GetSupportedModels(provider, config.ApiKey);

            if (model == null)
            {
                var modelList = string.Join("\n", models.Select(m => $"• {m.Name} (`{m.Id}`)"));
                await ctx.Interaction.RespondAsync(embed: new EmbedBuilder()
                    .WithOkColor()
                    .WithDescription(Strings.AiModelList(ctx.Guild.Id, provider.ToString(), modelList))
                    .Build());
                return;
            }

            if (!models.Any(m => m.Id.Equals(model, StringComparison.OrdinalIgnoreCase)))
            {
                await ctx.Interaction.RespondAsync(embed: new EmbedBuilder()
                    .WithErrorColor()
                    .WithDescription(Strings.AiInvalidModel(ctx.Guild.Id, model, provider.ToString()))
                    .Build());
                return;
            }

            config.Provider = (int)provider;
            config.Model = model;
            await Service.UpdateConfig(config);

            await ctx.Interaction.RespondAsync(embed: new EmbedBuilder()
                .WithOkColor()
                .WithDescription(Strings.AiModelChanged(ctx.Guild.Id, model))
                .Build());
        }

        /// <summary>
        ///     Sets the API key for the configured AI provider.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("key", "Set the API key for the AI service")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.Administrator)]
        public async Task AiKey()
        {
            var component = new ComponentBuilder()
                .WithButton(Strings.AiKeyClickToSet(ctx.Guild.Id), "setaikey")
                .Build();
            await ctx.Interaction.RespondAsync(Strings.EmptyResponse(ctx.Guild.Id), components: component);
        }

        /// <summary>
        ///     Sets the system prompt used for AI conversations.
        /// </summary>
        /// <param name="prompt">The system prompt to set.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("prompt", "Set the system prompt for the AI")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageGuild)]
        public async Task AiPrompt(string prompt)
        {
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);
            config.SystemPrompt = prompt;
            await Service.UpdateConfig(config);

            await ctx.Interaction.RespondAsync(embed: new EmbedBuilder()
                .WithOkColor()
                .WithDescription(Strings.AiSystemPromptUpdated(ctx.Guild.Id))
                .Build());
        }

        /// <summary>
        ///     Sets the webhook for AI responses in this guild. Leaving the name empty disables the webhook.
        /// </summary>
        /// <param name="name">The name of the webhook. If null, disables the webhook.</param>
        /// <param name="avatar">Optional URL for the webhook's avatar.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("webhook", "Set or disable the webhook used for AI responses")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.Administrator)]
        [RequireBotPermission(GuildPermission.ManageWebhooks)]
        public async Task AiWebhook(
            [Summary("name", "Webhook name. Leave empty to disable the webhook")]
            string? name = null,
            [Summary("avatar", "Url of the webhook avatar")]
            string? avatar = null)
        {
            await DeferAsync();
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);
            var channel = await ctx.Guild.GetTextChannelAsync(config.ChannelId);

            if (name is null)
            {
                await Service.SetWebhook(ctx.Guild.Id, null);
                await ConfirmAsync(Strings.AiWebhookDisabled(ctx.Guild.Id));
                return;
            }

            if (channel is null)
            {
                await ErrorAsync(Strings.AiNoChannelSet(ctx.Guild.Id, Config.Prefix));
                return;
            }

            if (avatar is not null)
            {
                if (!Uri.IsWellFormedUriString(avatar, UriKind.Absolute))
                {
                    await ErrorAsync(Strings.AiWebhookInvalidAvatar(ctx.Guild.Id));
                    return;
                }

                var http = new HttpClient();
                using var sr = await http.GetAsync(avatar, HttpCompletionOption.ResponseHeadersRead);
                var imgData = await sr.Content.ReadAsByteArrayAsync();
                var imgStream = imgData.ToStream();
                await using var _ = imgStream;
                var webhook = await channel.CreateWebhookAsync(name, imgStream);
                await Service.SetWebhook(ctx.Guild.Id,
                    $"https://discord.com/api/webhooks/{webhook.Id}/{webhook.Token}");
            }
            else
            {
                var webhook = await channel.CreateWebhookAsync(name);
                await Service.SetWebhook(ctx.Guild.Id,
                    $"https://discord.com/api/webhooks/{webhook.Id}/{webhook.Token}");
            }

            await ConfirmAsync(Strings.AiWebhookSet(ctx.Guild.Id));
        }

        /// <summary>
        ///     Enables or disables web search for AI (Claude only).
        /// </summary>
        /// <param name="enabled">Whether to enable or disable web search.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("web-search", "Enable or disable web search for AI responses (Claude only)")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageGuild)]
        public async Task AiWebSearch(bool enabled)
        {
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);

            if (config.Provider != (int)AiService.AiProvider.Claude)
            {
                await ErrorAsync(Strings.AiWebSearchClaudeOnly(ctx.Guild.Id));
                return;
            }

            config.WebSearchEnabled = enabled;
            await Service.UpdateConfig(config);

            if (enabled)
                await ConfirmAsync(Strings.AiWebSearchEnabled(ctx.Guild.Id));
            else
                await ConfirmAsync(Strings.AiWebSearchDisabled(ctx.Guild.Id));
        }

        /// <summary>
        ///     Lets the assistant stop answering members who keep abusing it, or turns that off.
        /// </summary>
        /// <param name="enabled">Whether the assistant may block members.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("abuse-block", "Let the assistant stop answering members who keep abusing it")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageGuild)]
        public async Task AiAbuseBlock(bool enabled)
        {
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);
            if (enabled && config.TranscriptChannelId == 0)
            {
                await ErrorAsync(Strings.AiAbuseBlockNeedsChannel(ctx.Guild.Id));
                return;
            }

            config.AbuseBlockEnabled = enabled;
            await Service.UpdateConfig(config);
            await ConfirmAsync(enabled
                ? Strings.AiAbuseBlockEnabled(ctx.Guild.Id)
                : Strings.AiAbuseBlockDisabled(ctx.Guild.Id));
        }

        /// <summary>
        ///     Lets the assistant answer a member it blocked.
        /// </summary>
        /// <param name="user">The member to unblock.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("unblock", "Let the assistant answer a member it blocked")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageMessages)]
        public async Task AiUnblock(
            [Summary("user", "The member to unblock")]
            IUser user)
        {
            if (await blocks.UnblockAsync(ctx.Guild.Id, user.Id))
                await ConfirmAsync(Strings.AiBlockLiftedReply(ctx.Guild.Id, user.Mention));
            else
                await ErrorAsync(Strings.AiBlockNone(ctx.Guild.Id, user.Mention));
        }

        /// <summary>
        ///     Handles the unblock button on a block's log entry.
        /// </summary>
        /// <param name="userId">The blocked member's user ID.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [ComponentInteraction(AiBlockService.LiftButtonPrefix + "*", true)]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageMessages)]
        public async Task AiUnblockButton(ulong userId)
        {
            var lifted = await blocks.UnblockAsync(ctx.Guild.Id, userId);
            var component = (SocketMessageComponent)ctx.Interaction;
            var embed = component.Message.Embeds.FirstOrDefault()?.ToEmbedBuilder()
                .WithOkColor()
                .WithFooter(Strings.AiBlockLifted(ctx.Guild.Id, ctx.User.Username));
            await component.UpdateAsync(x =>
            {
                if (embed != null)
                    x.Embed = embed.Build();
                x.Components = new ComponentBuilder().Build();
            });
            await FollowupAsync(lifted
                ? Strings.AiBlockLiftedReply(ctx.Guild.Id, MentionUtils.MentionUser(userId))
                : Strings.AiBlockNone(ctx.Guild.Id, MentionUtils.MentionUser(userId)), ephemeral: true,
                allowedMentions: AllowedMentions.None);
        }

        /// <summary>
        ///     Sets or displays the custom embed template for AI responses.
        ///     Use %airesponse% to specify where the AI response should appear in the embed.
        /// </summary>
        /// <param name="view">When true, shows the current template instead of opening the editor.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("custom-embed", "Set or view the custom embed template for AI responses")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.Administrator)]
        public async Task AiCustomEmbed(
            [Summary("view", "Show the current template instead of editing it")]
            bool view = false)
        {
            if (!view)
            {
                await RespondWithModalAsync<AiCustomEmbedModal>("utility_ai_custom_embed");
                return;
            }

            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);
            if (string.IsNullOrEmpty(config.CustomEmbed))
            {
                await ErrorAsync(Strings.AiNoCustomEmbed(ctx.Guild.Id));
                return;
            }

            await ConfirmAsync(config.CustomEmbed);
        }

        /// <summary>
        ///     Handles the custom embed modal and stores the submitted template.
        /// </summary>
        /// <param name="modal">The modal containing the embed template.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [ModalInteraction("utility_ai_custom_embed", true)]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.Administrator)]
        public async Task AiCustomEmbedSubmitted(AiCustomEmbedModal modal)
        {
            await Service.SetCustomEmbed(ctx.Guild.Id, modal.EmbedTemplate);
            await ConfirmAsync(Strings.AiCustomEmbedSet(ctx.Guild.Id));
        }

        /// <summary>
        ///     Shows a member what the AI assistant does with their data, with buttons to opt out of lookups and to
        ///     clear their conversation.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("privacy", "See what the AI assistant does with your data and opt out")]
        [RequireContext(ContextType.Guild)]
        public async Task AiPrivacy()
        {
            var (embed, components) = await PrivacyPanel();
            await RespondAsync(embed: embed, components: components, ephemeral: true);
        }

        /// <summary>
        ///     Handles the opt out and opt in buttons on the privacy panel.
        /// </summary>
        /// <param name="choice">"out" to opt out of lookups, "in" to opt back in.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [ComponentInteraction("aiprivacy.opt.*", true)]
        [RequireContext(ContextType.Guild)]
        public async Task AiPrivacyOpt(string choice)
        {
            var optOut = choice == "out";
            await privacy.SetOptOutAsync(ctx.User.Id, optOut);

            var (embed, components) = await PrivacyPanel();
            await ((SocketMessageComponent)ctx.Interaction).UpdateAsync(x =>
            {
                x.Embed = embed;
                x.Components = components;
            });
            await FollowupAsync(
                optOut ? Strings.AiPrivacyOptedOut(ctx.Guild.Id) : Strings.AiPrivacyOptedIn(ctx.Guild.Id),
                ephemeral: true);
        }

        /// <summary>
        ///     Handles the button that clears the pressing member's own AI conversation.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        [ComponentInteraction("aiprivacy.clear", true)]
        [RequireContext(ContextType.Guild)]
        public async Task AiPrivacyClear()
        {
            await Service.ClearConversation(ctx.Guild.Id, ctx.User.Id);
            await RespondAsync(Strings.AiConversationDeleted(ctx.Guild.Id), ephemeral: true);
        }

        private async Task<(Discord.Embed Embed, MessageComponent Components)> PrivacyPanel()
        {
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);
            var optedOut = await privacy.IsOptedOutAsync(ctx.User.Id);

            var lines = new List<string>
            {
                Strings.AiPrivacyChat(ctx.Guild.Id), Strings.AiPrivacyLookups(ctx.Guild.Id)
            };
            if (config.TranscriptChannelId != 0)
                lines.Add(Strings.AiPrivacyStaff(ctx.Guild.Id));
            if (config.AbuseBlockEnabled)
                lines.Add(Strings.AiPrivacyBlock(ctx.Guild.Id));
            if (await blocks.HasBlockAsync(ctx.Guild.Id, ctx.User.Id))
                lines.Add(Format.Bold(Strings.AiPrivacyBlocked(ctx.Guild.Id)));
            lines.Add(Format.Bold(optedOut
                ? Strings.AiPrivacyStatusOut(ctx.Guild.Id)
                : Strings.AiPrivacyStatusIn(ctx.Guild.Id)));

            var embed = new EmbedBuilder()
                .WithOkColor(ctx.Guild.Id)
                .WithTitle(Strings.AiPrivacyTitle(ctx.Guild.Id))
                .WithDescription(string.Join("\n\n", lines))
                .Build();

            var components = new ComponentBuilder()
                .WithButton(
                    optedOut ? Strings.AiPrivacyOptIn(ctx.Guild.Id) : Strings.AiPrivacyOptOut(ctx.Guild.Id),
                    optedOut ? "aiprivacy.opt.in" : "aiprivacy.opt.out",
                    optedOut ? ButtonStyle.Secondary : ButtonStyle.Danger)
                .WithButton(Strings.AiPrivacyClear(ctx.Guild.Id), "aiprivacy.clear", ButtonStyle.Secondary)
                .Build();

            return (embed, components);
        }

        /// <summary>
        ///     Clears a member's AI conversation, or every conversation in the server.
        /// </summary>
        /// <param name="user">The member whose conversation is cleared. Leave empty to clear everyone's.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("clear", "Clear a member's AI conversation, or everyone's")]
        [RequireContext(ContextType.Guild)]
        [SlashUserPerm(GuildPermission.ManageMessages)]
        public async Task AiClear(
            [Summary("user", "The member to clear. Leave empty to clear everyone's")]
            IUser? user = null)
        {
            if (user is null)
            {
                var cleared = await Service.ClearAllConversations(ctx.Guild.Id);
                await ConfirmAsync(Strings.AiConversationsClearedAll(ctx.Guild.Id, cleared));
                return;
            }

            if (await Service.ClearConversation(ctx.Guild.Id, user.Id))
                await ConfirmAsync(Strings.AiConversationClearedFor(ctx.Guild.Id, user.Mention));
            else
                await ErrorAsync(Strings.AiConversationNoneFor(ctx.Guild.Id, user.Mention));
        }

        /// <summary>
        ///     Shows the current AI configuration for the guild.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        [SlashCommand("config", "Show current AI configuration")]
        [RequireContext(ContextType.Guild)]
        public async Task AiConfig()
        {
            var config = await Service.GetOrCreateConfig(ctx.Guild.Id);

            await ctx.Interaction.RespondAsync(embed: new EmbedBuilder()
                .WithTitle(Strings.AiConfigTitle(ctx.Guild.Id))
                .WithDescription(Strings.AiConfigDescription(
                    ctx.Guild.Id,
                    config.Enabled,
                    config.ChannelId,
                    config.Provider,
                    config.Model ?? "Not Set",
                    config.TokensUsed))
                .WithOkColor()
                .Build());
        }
    }
}