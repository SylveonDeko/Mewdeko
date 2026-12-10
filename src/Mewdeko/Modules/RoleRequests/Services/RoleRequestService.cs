using System.Net;
using DataModel;
using Discord.Net;
using LinqToDB;
using LinqToDB.Async;
using Mewdeko.Modules.Administration.Services;
using Mewdeko.Modules.RoleMenus.Services;
using Mewdeko.Modules.RoleRequests.Common;
using Mewdeko.Modules.Xp.Services;
using Mewdeko.Services.Strings;

namespace Mewdeko.Modules.RoleRequests.Services;

/// <summary>
///     Answers members who ask for a role in chat with a button, and applies the change when they press it.
/// </summary>
public class RoleRequestService : INService
{
    /// <summary>
    ///     The most roles one reply offers.
    /// </summary>
    public const int MaxOffers = 25;

    private const int MaxButtons = 10;
    private const int ButtonsPerRow = 5;
    private static readonly TimeSpan OfferLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan IndexLifetime = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan OnboardingLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan OnboardingFailureLifetime = TimeSpan.FromMinutes(1);

    private readonly DiscordShardedClient client;
    private readonly ConcurrentDictionary<ulong, RoleRequestConfig> configs = new();
    private readonly IDataConnectionFactory dbFactory;
    private readonly GuildSettingsService guildSettings;
    private readonly ConcurrentDictionary<ulong, IndexEntry> indexes = new();
    private readonly RoleRequestLimiter limiter = new(TimeProvider.System);
    private readonly ILogger<RoleRequestService> logger;
    private readonly RoleRequestMatcher matcher = RoleRequestMatcher.Default;
    private readonly OnboardingRoleCache onboarding;
    private readonly RoleCommandsService reactionRoles;
    private readonly RoleMenuService roleMenus;
    private readonly SelfAssignedRolesService selfAssigned;
    private readonly GeneratedBotStrings strings;
    private readonly XpService xp;
    private readonly RoleRequestAi assistant;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RoleRequestService" /> class.
    /// </summary>
    /// <param name="client">The Discord client.</param>
    /// <param name="dbFactory">The database connection factory.</param>
    /// <param name="eventHandler">The event handler.</param>
    /// <param name="strings">The generated bot strings.</param>
    /// <param name="selfAssigned">The self assignable roles service.</param>
    /// <param name="roleMenus">The role menu service.</param>
    /// <param name="reactionRoles">The reaction role service.</param>
    /// <param name="guildSettings">The guild settings service.</param>
    /// <param name="xp">The XP service, for level requirements.</param>
    /// <param name="assistant">Picks roles from a description with the server's Anthropic model.</param>
    /// <param name="logger">The logger instance.</param>
    public RoleRequestService(DiscordShardedClient client, IDataConnectionFactory dbFactory,
        EventHandler eventHandler, GeneratedBotStrings strings, SelfAssignedRolesService selfAssigned,
        RoleMenuService roleMenus, RoleCommandsService reactionRoles, GuildSettingsService guildSettings,
        XpService xp, RoleRequestAi assistant, ILogger<RoleRequestService> logger)
    {
        this.client = client;
        this.dbFactory = dbFactory;
        this.strings = strings;
        this.selfAssigned = selfAssigned;
        this.roleMenus = roleMenus;
        this.reactionRoles = reactionRoles;
        this.guildSettings = guildSettings;
        this.xp = xp;
        this.assistant = assistant;
        this.logger = logger;
        onboarding = new OnboardingRoleCache(FetchOnboardingAsync, TimeProvider.System, OnboardingLifetime,
            OnboardingFailureLifetime);

        eventHandler.Subscribe("MessageReceived", "RoleRequestService", OnMessageReceived);
        eventHandler.Subscribe("RoleCreated", "RoleRequestService", OnRoleChanged);
        eventHandler.Subscribe("RoleDeleted", "RoleRequestService", OnRoleChanged);
        eventHandler.Subscribe("RoleUpdated", "RoleRequestService", OnRoleUpdated);
    }

    #region Settings

    /// <summary>
    ///     Gets a guild's settings, or the defaults when it has none.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <returns>The settings.</returns>
    public async Task<RoleRequestSetting> GetSettingsAsync(ulong guildId)
    {
        return (await GetConfigAsync(guildId)).Row;
    }

    /// <summary>
    ///     Changes a guild's settings and drops what was built from the old ones.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <param name="change">Applies the change to a copy of the settings.</param>
    /// <returns>The settings as they are now.</returns>
    public async Task<RoleRequestSetting> UpdateAsync(ulong guildId, Action<RoleRequestSetting> change)
    {
        var current = await GetSettingsAsync(guildId);
        var copy = RoleRequestRules.Clone(current);
        change(copy);
        RoleRequestRules.Clamp(copy);

        await using var db = await dbFactory.CreateConnectionAsync();
        if (await db.RoleRequestSettings.AnyAsync(x => x.GuildId == guildId))
            await db.UpdateAsync(copy);
        else
            copy.Id = await db.InsertWithInt32IdentityAsync(copy);

        configs[guildId] = new RoleRequestConfig(copy);
        indexes.TryRemove(guildId, out _);
        return copy;
    }

    /// <summary>
    ///     Gets the extra keywords of every role in a guild.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <returns>The keywords by role.</returns>
    public async Task<Dictionary<ulong, List<string>>> GetKeywordsAsync(ulong guildId)
    {
        await using var db = await dbFactory.CreateConnectionAsync();
        var rows = await db.RoleRequestKeywords.Where(x => x.GuildId == guildId).OrderBy(x => x.Id).ToListAsync();
        return rows.GroupBy(x => x.RoleId).ToDictionary(x => x.Key, x => x.Select(k => k.Keyword).ToList());
    }

    /// <summary>
    ///     Replaces the extra keywords of a role.
    /// </summary>
    /// <param name="guildId">The guild ID.</param>
    /// <param name="roleId">The role ID.</param>
    /// <param name="keywords">The keywords as entered.</param>
    /// <returns>The keywords as stored.</returns>
    public async Task<List<string>> SetKeywordsAsync(ulong guildId, ulong roleId, IEnumerable<string?> keywords)
    {
        var cleaned = RoleRequestRules.CleanKeywords(keywords);
        await using var db = await dbFactory.CreateConnectionAsync();
        await db.RoleRequestKeywords.Where(x => x.GuildId == guildId && x.RoleId == roleId).DeleteAsync();
        foreach (var keyword in cleaned)
        {
            await db.InsertAsync(new RoleRequestKeyword
            {
                GuildId = guildId, RoleId = roleId, Keyword = keyword, DateAdded = DateTime.UtcNow
            });
        }

        indexes.TryRemove(guildId, out _);
        return cleaned;
    }

    #endregion

    #region Scope

    /// <summary>
    ///     Lists the roles members can currently request, with their keywords and suggested ones.
    /// </summary>
    /// <param name="guild">The guild.</param>
    /// <param name="refreshOnboarding">Whether to read the server's onboarding again.</param>
    /// <returns>The roles, highest first.</returns>
    public async Task<List<RoleRequestScopeEntry>> GetScopeAsync(SocketGuild guild, bool refreshOnboarding)
    {
        var config = await GetConfigAsync(guild.Id);
        var allowed = await CollectAllowedAsync(guild, config.Row, refreshOnboarding);
        var keywords = await GetKeywordsAsync(guild.Id);
        if (refreshOnboarding)
            indexes.TryRemove(guild.Id, out _);

        var entries = new List<RoleRequestScopeEntry>();
        foreach (var (roleId, sources) in allowed)
        {
            var role = guild.GetRole(roleId);
            if (role is null)
                continue;

            var current = keywords.GetValueOrDefault(roleId) ?? [];
            var own = string.Join(' ', RoleRequestText.Tokenize(role.Name));
            var suggestions = RoleKeywordSuggester.Suggest(role.Name)
                .Where(x => x != own && !current.Contains(x))
                .ToList();

            entries.Add(new RoleRequestScopeEntry(role.Id, role.Name, role.Position,
                sources.Select(x => x.Source).Distinct().OrderBy(x => x).ToList(), current, suggestions));
        }

        return entries.OrderByDescending(x => x.Position).ToList();
    }

    private async Task<Dictionary<ulong, List<RoleSourceRef>>> CollectAllowedAsync(SocketGuild guild,
        RoleRequestSetting config, bool refreshOnboarding)
    {
        var found = new Dictionary<ulong, List<RoleSourceRef>>();

        void Add(ulong roleId, RoleSourceRef source)
        {
            if (roleId == guild.Id || guild.GetRole(roleId) is null)
                return;
            if (!found.TryGetValue(roleId, out var list))
                found[roleId] = list = [];
            list.Add(source);
        }

        if (config.UseSelfAssignable)
        {
            var (_, _, roles) = await selfAssigned.GetAdAndRoles(guild.Id);
            foreach (var role in roles ?? [])
                Add(role.RoleId, new RoleSourceRef(RoleRequestSource.SelfAssignable, role.Id, Level: role.LevelRequirement));
        }

        if (config.UseRoleMenus)
        {
            foreach (var menu in roleMenus.GetActiveMenus(guild.Id))
            foreach (var option in menu.Options)
                Add(option.RoleId, new RoleSourceRef(RoleRequestSource.RoleMenu, menu.Id));
        }

        if (config.UseReactionRoles)
        {
            var messages = await guildSettings.GetReactionRoles(guild.Id);
            foreach (var message in messages ?? [])
            foreach (var role in message.ReactionRoles ?? [])
                Add(role.RoleId, new RoleSourceRef(RoleRequestSource.ReactionRole, message.Id));
        }

        if (config.UseOnboarding)
        {
            var prompts = await onboarding.GetAsync(guild.Id, refreshOnboarding);
            foreach (var prompt in prompts)
            foreach (var option in prompt.Options)
            foreach (var roleId in option.RoleIds)
                Add(roleId, new RoleSourceRef(RoleRequestSource.Onboarding, 0, prompt.Id, option.Id));
        }

        return found;
    }

    private async Task<IReadOnlyList<OnboardingPromptData>> FetchOnboardingAsync(ulong guildId)
    {
        var guild = client.GetGuild(guildId);
        if (guild is null)
            return [];

        try
        {
            var result = await ((IGuild)guild).GetOnboardingAsync();
            if (result is null || !result.IsEnabled)
                return [];

            return result.Prompts
                .Select(p => new OnboardingPromptData(p.Id, p.IsSingleSelect,
                    p.Options.Select(o => new OnboardingOptionData(o.Id, o.RoleIds.ToList())).ToList()))
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not read onboarding for {GuildId}", guildId);
            throw;
        }
    }

    #endregion

    #region Messages

    private async Task OnMessageReceived(SocketMessage msg)
    {
        if (msg is not SocketUserMessage { Channel: SocketTextChannel channel, Author: SocketGuildUser member } message ||
            member.IsBot || member.IsWebhook || message.Source != MessageSource.User ||
            message.Type is not (MessageType.Default or MessageType.Reply))
            return;

        try
        {
            var guildId = channel.Guild.Id;
            if (!configs.TryGetValue(guildId, out var config))
                config = await GetConfigAsync(guildId);

            if (!config.Row.Enabled)
                return;

            var listenId = channel is SocketThreadChannel thread && thread.ParentChannel is { } parent
                ? parent.Id
                : channel.Id;
            if (!config.Channels.Contains(listenId))
                return;

            if (config.Row.MinMemberAgeMinutes > 0 && (member.JoinedAt is not { } joined ||
                                                      DateTimeOffset.UtcNow - joined <
                                                      TimeSpan.FromMinutes(config.Row.MinMemberAgeMinutes)))
                return;

            var request = matcher.DetectIntent(message.Content);
            if (request is null && !config.Row.UseAi)
                return;

            var index = await GetIndexAsync(channel.Guild, config);
            var reply = request?.Intent switch
            {
                null => null,
                RoleRequestIntent.ListAvailable or RoleRequestIntent.ListMine =>
                    await AnswerListAsync(channel, message, member, config, index,
                        request.Intent == RoleRequestIntent.ListMine),
                RoleRequestIntent.Suggest => await AnswerIdeaAsync(channel, message, member, config, index, request),
                _ => await AnswerRequestAsync(channel, message, member, config, index, request)
            };
            reply ??= await AnswerWithAssistantAsync(channel, message, member, config, index);

            if (reply is not null && config.Row.DeleteAfterSeconds > 0)
                _ = DeleteLaterAsync(reply, config.Row.DeleteAfterSeconds);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Role request failed in {ChannelId}", message.Channel.Id);
        }
    }

    private bool CanReply(SocketTextChannel channel, SocketGuildUser member, RoleRequestConfig config)
    {
        var verdict = limiter.TryAcquire(channel.Guild.Id, channel.Id, member.Id,
            RoleRequestRules.LimitsOf(config.Row));
        return verdict == RoleRequestVerdict.Allowed &&
               channel.Guild.CurrentUser.GetPermissions(channel).SendMessages;
    }

    private static MessageReference ReplyTo(SocketTextChannel channel, SocketUserMessage message)
    {
        return new MessageReference(message.Id, channel.Id, channel.Guild.Id, false);
    }

    private async Task<IUserMessage?> AnswerRequestAsync(SocketTextChannel channel, SocketUserMessage message,
        SocketGuildUser member, RoleRequestConfig config, GuildIndex index, RoleRequestIntentMatch request)
    {
        var analysis = matcher.FindRoles(request, index.Names);
        if (analysis is null)
            return null;

        var offerable = analysis.AllowedRoleIds
            .Where(id => index.Allowed.ContainsKey(id) && channel.Guild.GetRole(id) is not null)
            .Take(MaxOffers)
            .ToList();
        if (offerable.Count == 0 && !(config.Row.ReplyWhenNotAssignable && analysis.BlockedRoleIds.Count > 0))
            return null;

        if (!CanReply(channel, member, config))
            return null;

        return offerable.Count == 0
            ? await SendNotAssignableAsync(channel, message, analysis.BlockedRoleIds)
            : await SendOfferAsync(channel, message, member, config.Row, analysis.Intent, offerable);
    }

    private async Task<IUserMessage?> AnswerListAsync(SocketTextChannel channel, SocketUserMessage message,
        SocketGuildUser member, RoleRequestConfig config, GuildIndex index, bool mine)
    {
        var guild = channel.Guild;
        var held = member.Roles.Select(x => x.Id).ToHashSet();
        var roles = index.Allowed.Keys
            .Select(guild.GetRole)
            .Where(role => role is not null && held.Contains(role.Id) == mine)
            .OrderByDescending(role => role.Position)
            .ToList();

        if (!CanReply(channel, member, config))
            return null;

        if (roles.Count == 0)
        {
            var none = mine ? strings.RolerequestListMineNone(guild.Id) : strings.RolerequestListAvailableNone(guild.Id);
            return await channel.SendMessageAsync(none, allowedMentions: AllowedMentions.None,
                messageReference: ReplyTo(channel, message));
        }

        var offers = roles.Take(MaxOffers).Select(role => new RoleOffer(role.Id, mine, false)).ToList();
        var lines = new List<string>
        {
            string.Join(", ", offers.Select(x => MentionUtils.MentionRole(x.RoleId)))
        };
        if (roles.Count > offers.Count)
            lines.Add(strings.RolerequestListMore(guild.Id, roles.Count - offers.Count));

        var builder = new EmbedBuilder()
            .WithTitle(mine ? strings.RolerequestListMineTitle(guild.Id) : strings.RolerequestListAvailableTitle(guild.Id))
            .WithDescription(string.Join('\n', lines));

        return await channel.SendMessageAsync(embed: WithColor(builder, guild, config.Row).Build(),
            components: BuildComponents(guild, member.Id, offers), allowedMentions: AllowedMentions.None,
            messageReference: ReplyTo(channel, message));
    }

    private async Task<IUserMessage?> AnswerIdeaAsync(SocketTextChannel channel, SocketUserMessage message,
        SocketGuildUser member, RoleRequestConfig config, GuildIndex index, RoleRequestIntentMatch request)
    {
        var asRequest = request with { Intent = RoleRequestIntent.Get };
        if (matcher.FindRoles(asRequest, index.Names) is not null)
            return await AnswerRequestAsync(channel, message, member, config, index, asRequest);

        var guild = channel.Guild;
        if (config.Row.IdeaChannelId is not { } staffId || guild.GetTextChannel(staffId) is not { } staff)
            return null;

        var name = matcher.FindSuggestedName(request);
        if (name is null)
            return null;

        var botPermissions = guild.CurrentUser.GetPermissions(staff);
        if (!botPermissions.SendMessages || !botPermissions.EmbedLinks || !CanReply(channel, member, config))
            return null;

        var idea = new EmbedBuilder()
            .WithTitle(strings.RolerequestIdeaTitle(guild.Id))
            .WithDescription(strings.RolerequestIdeaText(guild.Id, member.Mention, Format.Bold(name),
                message.GetJumpUrl()));
        await staff.SendMessageAsync(embed: WithColor(idea, guild, config.Row).Build(),
            allowedMentions: AllowedMentions.None);

        return await channel.SendMessageAsync(strings.RolerequestIdeaSent(guild.Id, Format.Bold(name)),
            allowedMentions: AllowedMentions.None, messageReference: ReplyTo(channel, message));
    }

    private async Task<IUserMessage?> AnswerWithAssistantAsync(SocketTextChannel channel, SocketUserMessage message,
        SocketGuildUser member, RoleRequestConfig config, GuildIndex index)
    {
        var content = message.Content;
        if (!config.Row.UseAi || string.IsNullOrWhiteSpace(content) ||
            content.Length > RoleRequestMatcher.MaxMessageLength ||
            !RoleRequestAiText.Mentions(RoleRequestText.Tokenize(RoleRequestText.StripQuoted(content))))
            return null;

        var guild = channel.Guild;
        var roles = index.Allowed.Keys
            .Select(guild.GetRole)
            .Where(role => role is not null)
            .OrderByDescending(role => role.Position)
            .Take(RoleRequestAiText.MaxRoles)
            .Select(role => new RoleRequestAiRole(role.Id, role.Name, index.Keywords.GetValueOrDefault(role.Id) ?? []))
            .ToList();
        if (roles.Count == 0 || !CanReply(channel, member, config))
            return null;

        var picked = await assistant.PickAsync(guild.Id, roles, content, member.Id);
        var offerable = picked.Where(id => guild.GetRole(id) is not null).ToList();
        return offerable.Count == 0
            ? null
            : await SendOfferAsync(channel, message, member, config.Row, RoleRequestIntent.Get, offerable);
    }

    private static EmbedBuilder WithColor(EmbedBuilder builder, SocketGuild guild, RoleRequestSetting config)
    {
        return config.EmbedColor is { } color ? builder.WithColor(new Color((uint)color)) : builder.WithOkColor(guild.Id);
    }

    private async Task<IUserMessage?> SendNotAssignableAsync(SocketTextChannel channel, SocketUserMessage message,
        IReadOnlyList<ulong> roleIds)
    {
        var names = string.Join(", ",
            roleIds.Take(5).Select(id => channel.Guild.GetRole(id)?.Name).Where(x => x is not null));
        if (names.Length == 0)
            return null;

        return await channel.SendMessageAsync(strings.RolerequestNotAssignable(channel.Guild.Id, Format.Bold(names)),
            allowedMentions: AllowedMentions.None,
            messageReference: new MessageReference(message.Id, channel.Id, channel.Guild.Id, false));
    }

    private async Task<IUserMessage> SendOfferAsync(SocketTextChannel channel, SocketUserMessage message,
        SocketGuildUser member, RoleRequestSetting config, RoleRequestIntent intent, IReadOnlyList<ulong> roleIds)
    {
        var guild = channel.Guild;
        var held = member.Roles.Select(x => x.Id).ToList();
        var offers = RoleOfferPlanner.Plan(intent, roleIds, held);
        var embed = BuildEmbed(guild, member, config, offers);
        var components = BuildComponents(guild, member.Id, offers);

        return await channel.SendMessageAsync(embed: embed, components: components,
            allowedMentions: AllowedMentions.None,
            messageReference: new MessageReference(message.Id, channel.Id, guild.Id, false));
    }

    private Discord.Embed BuildEmbed(SocketGuild guild, SocketGuildUser member, RoleRequestSetting config,
        IReadOnlyList<RoleOffer> offers)
    {
        string Mentions(IEnumerable<RoleOffer> subset)
        {
            return string.Join(", ", subset.Select(x => MentionUtils.MentionRole(x.RoleId)));
        }

        var adds = offers.Where(x => !x.Remove).ToList();
        var removes = offers.Where(x => x.Remove).ToList();

        string Render(string? template)
        {
            if (string.IsNullOrEmpty(template) || !template.Contains('%'))
                return template ?? "";

            return new ReplacementBuilder()
                .WithUser(member)
                .WithServer(client, guild)
                .WithOverride("%roles%", () => Mentions(offers))
                .WithOverride("%roles.add%", () => Mentions(adds))
                .WithOverride("%roles.remove%", () => Mentions(removes))
                .Build()
                .Replace(template) ?? template;
        }

        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(config.EmbedDescription))
        {
            lines.Add(Render(config.EmbedDescription));
        }
        else
        {
            AddLine(lines, adds.Where(x => !x.Flipped), x => strings.RolerequestTextAdd(guild.Id, member.Mention, x));
            AddLine(lines, adds.Where(x => x.Flipped),
                x => strings.RolerequestTextAddFlipped(guild.Id, member.Mention, x));
            AddLine(lines, removes.Where(x => !x.Flipped),
                x => strings.RolerequestTextRemove(guild.Id, member.Mention, x));
            AddLine(lines, removes.Where(x => x.Flipped),
                x => strings.RolerequestTextRemoveFlipped(guild.Id, member.Mention, x));
        }

        var title = string.IsNullOrWhiteSpace(config.EmbedTitle)
            ? strings.RolerequestDefaultTitle(guild.Id)
            : Render(config.EmbedTitle);
        var builder = new EmbedBuilder()
            .WithTitle(title.TrimTo(256, true))
            .WithDescription(string.Join('\n', lines).TrimTo(4096, true));
        return WithColor(builder, guild, config).Build();

        void AddLine(List<string> target, IEnumerable<RoleOffer> subset, Func<string, string> text)
        {
            var list = subset.ToList();
            if (list.Count > 0)
                target.Add(text(Mentions(list)));
        }
    }

    private MessageComponent BuildComponents(SocketGuild guild, ulong userId, IReadOnlyList<RoleOffer> offers)
    {
        var expiresAt = DateTimeOffset.UtcNow + OfferLifetime;
        var builder = new ComponentBuilder();

        if (offers.Count <= MaxButtons)
        {
            for (var i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var name = guild.GetRole(offer.RoleId)?.Name ?? offer.RoleId.ToString();
                var label = offer.Remove
                    ? strings.RolerequestButtonRemove(guild.Id, name)
                    : strings.RolerequestButtonAdd(guild.Id, name);
                builder.WithButton(label.TrimTo(80, true), RoleRequestIds.Button(offer.Remove, userId, offer.RoleId, expiresAt),
                    offer.Remove ? ButtonStyle.Secondary : ButtonStyle.Success, row: i / ButtonsPerRow);
            }

            return builder.Build();
        }

        var menu = new SelectMenuBuilder()
            .WithCustomId(RoleRequestIds.Select(userId, expiresAt))
            .WithPlaceholder(strings.RolerequestSelectPlaceholder(guild.Id))
            .WithMinValues(1)
            .WithMaxValues(offers.Count);
        foreach (var offer in offers)
        {
            var name = guild.GetRole(offer.RoleId)?.Name ?? offer.RoleId.ToString();
            var label = offer.Remove
                ? strings.RolerequestButtonRemove(guild.Id, name)
                : strings.RolerequestButtonAdd(guild.Id, name);
            menu.AddOption(label.TrimTo(100, true), RoleRequestIds.Value(offer.Remove, offer.RoleId));
        }

        return builder.WithSelectMenu(menu).Build();
    }

    private async Task DeleteLaterAsync(IUserMessage reply, int seconds)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds));
            await reply.DeleteAsync();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not delete role request reply {MessageId}", reply.Id);
        }
    }

    #endregion

    #region Index

    private async Task<GuildIndex> GetIndexAsync(SocketGuild guild, RoleRequestConfig config)
    {
        var now = DateTimeOffset.UtcNow;
        if (indexes.TryGetValue(guild.Id, out var cached) && cached.ExpiresAt > now)
            return await cached.Task;

        var entry = new IndexEntry(BuildIndexAsync(guild, config.Row), now + IndexLifetime);
        indexes[guild.Id] = entry;
        try
        {
            return await entry.Task;
        }
        catch (Exception)
        {
            indexes.TryRemove(new KeyValuePair<ulong, IndexEntry>(guild.Id, entry));
            throw;
        }
    }

    private async Task<GuildIndex> BuildIndexAsync(SocketGuild guild, RoleRequestSetting config)
    {
        var allowed = await CollectAllowedAsync(guild, config, false);
        var keywords = await GetKeywordsAsync(guild.Id);

        var candidates = new List<RoleCandidate>();
        foreach (var role in guild.Roles)
        {
            if (role.Id == guild.Id)
                continue;

            var isAllowed = allowed.ContainsKey(role.Id);
            if (!isAllowed && (!config.ReplyWhenNotAssignable || role.IsManaged))
                continue;

            candidates.Add(new RoleCandidate(role.Id, role.Name, keywords.GetValueOrDefault(role.Id) ?? [], isAllowed));
        }

        return new GuildIndex(RoleNameIndex.Build(candidates), allowed, keywords);
    }

    private Task OnRoleChanged(SocketRole role)
    {
        indexes.TryRemove(role.Guild.Id, out _);
        return Task.CompletedTask;
    }

    private Task OnRoleUpdated(SocketRole before, SocketRole after)
    {
        indexes.TryRemove(after.Guild.Id, out _);
        return Task.CompletedTask;
    }

    private async Task<RoleRequestConfig> GetConfigAsync(ulong guildId)
    {
        if (configs.TryGetValue(guildId, out var cached))
            return cached;

        await using var db = await dbFactory.CreateConnectionAsync();
        var row = await db.RoleRequestSettings.FirstOrDefaultAsync(x => x.GuildId == guildId)
                  ?? new RoleRequestSetting
                  {
                      GuildId = guildId, DateAdded = DateTime.UtcNow
                  };
        var config = new RoleRequestConfig(row);
        configs[guildId] = config;
        return config;
    }

    #endregion

    #region Presses

    /// <summary>
    ///     Handles a press on an offer button.
    /// </summary>
    /// <param name="component">The interaction.</param>
    /// <param name="action">"a" or "r" from the button.</param>
    /// <param name="userId">The member who asked, from the button.</param>
    /// <param name="roleId">The role, from the button.</param>
    /// <param name="expiry">When the button lapses, from the button.</param>
    /// <returns>A task that completes when the member has been answered.</returns>
    public async Task HandleButtonAsync(SocketMessageComponent component, string action, string userId, string roleId,
        string expiry)
    {
        if (!RoleRequestIds.TryParseButton(action, userId, roleId, expiry, out var offer, out var owner,
                out var expiresAt))
            return;

        await HandleAsync(component, owner, expiresAt, [offer]);
    }

    /// <summary>
    ///     Handles a pick on the offer select menu.
    /// </summary>
    /// <param name="component">The interaction.</param>
    /// <param name="userId">The member who asked, from the menu.</param>
    /// <param name="expiry">When the menu lapses, from the menu.</param>
    /// <returns>A task that completes when the member has been answered.</returns>
    public async Task HandleSelectAsync(SocketMessageComponent component, string userId, string expiry)
    {
        if (!RoleRequestIds.TryParseSelect(userId, expiry, out var owner, out var expiresAt))
            return;

        var offers = new List<RoleOffer>();
        foreach (var value in component.Data.Values ?? [])
        {
            if (RoleRequestIds.TryParseValue(value, out var offer) && offers.All(x => x.RoleId != offer.RoleId))
                offers.Add(offer);
        }

        if (offers.Count > 0)
            await HandleAsync(component, owner, expiresAt, offers);
    }

    private async Task HandleAsync(SocketMessageComponent component, ulong owner, DateTimeOffset expiresAt,
        IReadOnlyList<RoleOffer> offers)
    {
        if (component.User is not SocketGuildUser member || member.Guild is not { } guild)
            return;

        if (member.Id != owner)
        {
            await component.RespondAsync(strings.RolerequestNotYours(guild.Id), ephemeral: true,
                allowedMentions: AllowedMentions.None);
            return;
        }

        if (DateTimeOffset.UtcNow > expiresAt)
        {
            await component.RespondAsync(strings.RolerequestExpired(guild.Id), ephemeral: true,
                allowedMentions: AllowedMentions.None);
            return;
        }

        await component.DeferAsync();
        try
        {
            var config = await GetConfigAsync(guild.Id);
            if (!config.Row.Enabled)
            {
                await component.FollowupAsync(strings.RolerequestOff(guild.Id), ephemeral: true);
                return;
            }

            var allowed = await CollectAllowedAsync(guild, config.Row, false);
            var lines = new List<string>();
            var settled = new List<ulong>();
            foreach (var offer in offers.Take(MaxOffers))
            {
                var result = await ApplyAsync(guild, member, offer, allowed);
                lines.Add(result.Line);
                if (result.Settled)
                    settled.Add(offer.RoleId);
            }

            await RefreshComponentsAsync(component, settled);
            await component.FollowupAsync(string.Join('\n', lines), ephemeral: true,
                allowedMentions: AllowedMentions.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Role request press failed for {UserId} in {GuildId}", member.Id, guild.Id);
        }
    }

    private async Task<PressResult> ApplyAsync(SocketGuild guild, SocketGuildUser member, RoleOffer offer,
        Dictionary<ulong, List<RoleSourceRef>> allowed)
    {
        var role = guild.GetRole(offer.RoleId);
        var mention = MentionUtils.MentionRole(offer.RoleId);
        if (role is null || !allowed.TryGetValue(offer.RoleId, out var sources))
            return new PressResult(strings.RolerequestGone(guild.Id, mention), true);

        var holds = member.Roles.Any(x => x.Id == role.Id);
        if (offer.Remove && !holds)
            return new PressResult(strings.RolerequestDontHave(guild.Id, mention), true);
        if (!offer.Remove && holds)
            return new PressResult(strings.RolerequestAlreadyHave(guild.Id, mention), true);

        if (!CanManage(guild, role))
        {
            logger.LogDebug("Cannot change role {RoleId} in {GuildId}: missing permission, managed role or above me",
                role.Id, guild.Id);
            return new PressResult(strings.RolerequestCannot(guild.Id, mention), false);
        }

        string? note = null;
        foreach (var source in sources.OrderBy(x => x.Source))
        {
            var outcome = await GrantAsync(guild, member, role, offer.Remove, source);
            switch (outcome.Status)
            {
                case GrantStatus.Done:
                    return new PressResult(
                        offer.Remove
                            ? strings.RolerequestRemoved(guild.Id, mention)
                            : strings.RolerequestAdded(guild.Id, mention), true);
                case GrantStatus.Refused:
                    note ??= outcome.Note;
                    break;
                case GrantStatus.LevelRequired:
                    note ??= strings.RolerequestLevel(guild.Id, outcome.Level, mention);
                    break;
                case GrantStatus.Failed:
                    note ??= strings.RolerequestFailed(guild.Id, mention);
                    break;
            }
        }

        return new PressResult(note ?? strings.RolerequestNoChange(guild.Id, mention), false);
    }

    private static bool CanManage(SocketGuild guild, SocketRole role)
    {
        return guild.CurrentUser.GuildPermissions.ManageRoles && !role.IsManaged && role.Id != guild.Id &&
               role.Position < guild.CurrentUser.Hierarchy;
    }

    private async Task<GrantOutcome> GrantAsync(SocketGuild guild, SocketGuildUser member, SocketRole role,
        bool remove, RoleSourceRef source)
    {
        try
        {
            switch (source.Source)
            {
                case RoleRequestSource.SelfAssignable:
                    return await GrantSelfAssignableAsync(guild, member, role, remove, source);
                case RoleRequestSource.RoleMenu:
                    return await GrantRoleMenuAsync(member, role, remove, source);
                case RoleRequestSource.ReactionRole:
                    return await GrantReactionRoleAsync(guild, member, role, remove, source);
                default:
                    return await GrantOnboardingAsync(guild, member, role, remove);
            }
        }
        catch (HttpException ex) when (ex.HttpCode == HttpStatusCode.Forbidden)
        {
            logger.LogDebug(ex, "Discord refused role {RoleId} for {UserId} in {GuildId}", role.Id, member.Id,
                guild.Id);
            return new GrantOutcome(GrantStatus.Failed);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Granting role {RoleId} to {UserId} in {GuildId} failed", role.Id, member.Id,
                guild.Id);
            return new GrantOutcome(GrantStatus.Failed);
        }
    }

    private async Task<GrantOutcome> GrantSelfAssignableAsync(SocketGuild guild, SocketGuildUser member,
        SocketRole role, bool remove, RoleSourceRef source)
    {
        if (remove)
        {
            var (result, _) = await selfAssigned.Remove(member, role);
            return result == SelfAssignedRolesService.RemoveResult.Removed
                ? new GrantOutcome(GrantStatus.Done)
                : new GrantOutcome(result == SelfAssignedRolesService.RemoveResult.ErrNotPerms
                    ? GrantStatus.Failed
                    : GrantStatus.Refused);
        }

        if (source.Level > 0 && await xp.GetUserLevelAsync(guild.Id, member.Id) < source.Level)
            return new GrantOutcome(GrantStatus.LevelRequired, Level: source.Level);

        var (assigned, _, _) = await selfAssigned.Assign(member, role);
        return assigned switch
        {
            SelfAssignedRolesService.AssignResult.Assigned => new GrantOutcome(GrantStatus.Done),
            SelfAssignedRolesService.AssignResult.ErrNotPerms => new GrantOutcome(GrantStatus.Failed),
            _ => new GrantOutcome(GrantStatus.Refused)
        };
    }

    private async Task<GrantOutcome> GrantRoleMenuAsync(SocketGuildUser member, SocketRole role, bool remove,
        RoleSourceRef source)
    {
        var outcome = await roleMenus.RequestRoleAsync(member, source.Id, role.Id, !remove);
        if (outcome is null)
            return new GrantOutcome(GrantStatus.Refused);

        if (remove ? outcome.Removed.Contains(role.Id) : outcome.Added.Contains(role.Id))
            return new GrantOutcome(GrantStatus.Done);

        return outcome.Failed
            ? new GrantOutcome(GrantStatus.Failed)
            : new GrantOutcome(GrantStatus.Refused, outcome.Notes.FirstOrDefault());
    }

    private async Task<GrantOutcome> GrantReactionRoleAsync(SocketGuild guild, SocketGuildUser member,
        SocketRole role, bool remove, RoleSourceRef source)
    {
        var messages = await guildSettings.GetReactionRoles(guild.Id);
        var message = messages?.FirstOrDefault(x => x.Id == source.Id);
        var reactionRole = message?.ReactionRoles?.FirstOrDefault(x => x.RoleId == role.Id);
        if (message is null || reactionRole is null)
            return new GrantOutcome(GrantStatus.Refused);

        var done = remove
            ? await reactionRoles.RemoveReactionRoleAsync(member, message, reactionRole)
            : await reactionRoles.GrantReactionRoleAsync(member, message, reactionRole);
        return new GrantOutcome(done ? GrantStatus.Done : GrantStatus.Refused);
    }

    private async Task<GrantOutcome> GrantOnboardingAsync(SocketGuild guild, SocketGuildUser member,
        SocketRole role, bool remove)
    {
        var prompts = await onboarding.GetAsync(guild.Id);
        var plan = remove
            ? OnboardingRolePlanner.PlanRemove(prompts, role.Id)
            : OnboardingRolePlanner.PlanAdd(prompts, role.Id, member.Roles.Select(x => x.Id).ToList());
        if (plan is null)
            return new GrantOutcome(GrantStatus.Refused);

        var options = new RequestOptions
        {
            AuditLogReason = strings.RolerequestAuditReason(guild.Id)
        };
        var removable = plan.ToRemove.Where(id => guild.GetRole(id) is { } r && CanManage(guild, r)).ToList();
        if (removable.Count > 0)
            await member.RemoveRolesAsync(removable, options);
        if (plan.ToAdd.Count > 0)
            await member.AddRolesAsync(plan.ToAdd, options);
        return new GrantOutcome(GrantStatus.Done);
    }

    private async Task RefreshComponentsAsync(SocketMessageComponent component, IReadOnlyCollection<ulong> settled)
    {
        if (settled.Count == 0)
            return;

        try
        {
            var builder = ComponentBuilder.FromComponents(component.Message.Components);
            foreach (var row in builder.ActionRows)
            {
                row.Components.RemoveAll(x => x switch
                {
                    ButtonBuilder button => RoleOfButton(button.CustomId) is { } id && settled.Contains(id),
                    _ => false
                });

                foreach (var menu in row.Components.OfType<SelectMenuBuilder>().ToList())
                {
                    menu.Options?.RemoveAll(o => RoleOfValue(o.Value) is { } id && settled.Contains(id));
                    if (menu.Options is null || menu.Options.Count == 0)
                        row.Components.Remove(menu);
                    else
                        menu.MaxValues = Math.Min(menu.MaxValues, menu.Options.Count);
                }
            }

            builder.ActionRows.RemoveAll(x => x.Components.Count == 0);
            await component.ModifyOriginalResponseAsync(p => p.Components = builder.Build());
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not update role request buttons on {MessageId}", component.Message.Id);
        }
    }

    private static ulong? RoleOfButton(string? customId)
    {
        var parts = customId?.Split(':');
        return parts is { Length: 6 } && parts[0] == "rolereq" && ulong.TryParse(parts[4], out var id) ? id : null;
    }

    private static ulong? RoleOfValue(string? value)
    {
        return RoleRequestIds.TryParseValue(value, out var offer) ? offer.RoleId : null;
    }

    #endregion

    private sealed record IndexEntry(Task<GuildIndex> Task, DateTimeOffset ExpiresAt);

    private sealed record GuildIndex(
        RoleNameIndex Names,
        Dictionary<ulong, List<RoleSourceRef>> Allowed,
        Dictionary<ulong, List<string>> Keywords);

    private sealed record PressResult(string Line, bool Settled);

    private enum GrantStatus
    {
        Done,
        Refused,
        LevelRequired,
        Failed
    }

    private sealed record GrantOutcome(GrantStatus Status, string? Note = null, int Level = 0);
}

/// <summary>
///     A role members can request and where it comes from.
/// </summary>
/// <param name="Source">The system that lets members have the role.</param>
/// <param name="Id">The self assignable row, menu or reaction role message the role belongs to.</param>
/// <param name="PromptId">The onboarding question, for onboarding roles.</param>
/// <param name="OptionId">The onboarding answer, for onboarding roles.</param>
/// <param name="Level">The level a self assignable role asks for, 0 for none.</param>
public sealed record RoleSourceRef(RoleRequestSource Source, int Id, ulong PromptId = 0, ulong OptionId = 0,
    int Level = 0);

/// <summary>
///     A role in scope for requests, as shown on the dashboard.
/// </summary>
/// <param name="RoleId">The role ID.</param>
/// <param name="Name">The role name.</param>
/// <param name="Position">The role position.</param>
/// <param name="Sources">Which systems let members have the role.</param>
/// <param name="Keywords">The keywords saved for the role.</param>
/// <param name="Suggestions">Keywords that could be added.</param>
public sealed record RoleRequestScopeEntry(
    ulong RoleId,
    string Name,
    int Position,
    IReadOnlyList<RoleRequestSource> Sources,
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> Suggestions);
