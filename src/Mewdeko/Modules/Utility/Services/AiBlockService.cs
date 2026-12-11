using DataModel;
using Mewdeko.Modules.Permissions.Common;
using Mewdeko.Modules.Permissions.Services;
using Mewdeko.Services.Strings;

namespace Mewdeko.Modules.Utility.Services;

/// <summary>
///     Blocks members from the AI assistant with a permission rule, and lifts those blocks.
/// </summary>
public class AiBlockService : INService
{
    /// <summary>
    ///     The name the AI chat goes by in permission rules.
    /// </summary>
    public const string PermissionName = "aichat";

    /// <summary>
    ///     The start of the custom ID on the button that lifts a block.
    /// </summary>
    public const string LiftButtonPrefix = "aiblock.lift.";

    private const int MaxReasonLength = 1000;

    private readonly ILogger<AiBlockService> logger;
    private readonly PermissionService permissions;
    private readonly GeneratedBotStrings strings;

    /// <summary>
    ///     Initializes a new instance of the <see cref="AiBlockService" /> class.
    /// </summary>
    /// <param name="permissions">The permission service that stores the block rules.</param>
    /// <param name="strings">The localized strings service.</param>
    /// <param name="logger">The logger instance.</param>
    public AiBlockService(PermissionService permissions, GeneratedBotStrings strings, ILogger<AiBlockService> logger)
    {
        this.permissions = permissions;
        this.strings = strings;
        this.logger = logger;
    }

    /// <summary>
    ///     Whether a server lets the assistant block the member who is asking.
    /// </summary>
    /// <param name="config">The server's AI settings.</param>
    /// <param name="asker">The member asking.</param>
    /// <returns>True when blocking is on, staff get a log of it, and the member is not staff.</returns>
    public static bool CanBlock(GuildAiConfig config, SocketGuildUser asker)
    {
        return config.AbuseBlockEnabled && config.TranscriptChannelId != 0 && !IsStaff(asker);
    }

    /// <summary>
    ///     Whether a member is staff and can never be blocked.
    /// </summary>
    /// <param name="member">The member.</param>
    /// <returns>True for the owner and anyone who can manage messages.</returns>
    public static bool IsStaff(SocketGuildUser member)
    {
        return member.Guild.OwnerId == member.Id || member.GuildPermissions.Administrator ||
               member.GuildPermissions.ManageMessages;
    }

    /// <summary>
    ///     Whether a permission rule is one that names the AI chat.
    /// </summary>
    /// <param name="perm">The rule.</param>
    /// <returns>True for command rules on the AI chat.</returns>
    public static bool IsAiRule(Permission1 perm)
    {
        return perm.SecondaryTarget == (int)SecondaryPermissionType.Command &&
               string.Equals(perm.SecondaryTargetName, PermissionName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Whether the server's permission rules keep the assistant from answering a message.
    /// </summary>
    /// <param name="message">The message sent in the AI channel.</param>
    /// <param name="guildId">The server's ID.</param>
    /// <returns>True when a rule on the AI chat denies the author.</returns>
    public async Task<bool> IsBlockedAsync(IUserMessage message, ulong guildId)
    {
        var cache = await permissions.GetCacheFor(guildId);
        if (cache == null)
            return false;

        var rules = cache.Permissions.Where(IsAiRule).OrderBy(x => x.Index).ToList();
        return rules.Count > 0 && !rules.CheckPermissions(message, PermissionName, PermissionName, out _);
    }

    /// <summary>
    ///     Whether a member has a block rule on the AI chat.
    /// </summary>
    /// <param name="guildId">The server's ID.</param>
    /// <param name="userId">The member's user ID.</param>
    /// <returns>True when the member is blocked.</returns>
    public async Task<bool> HasBlockAsync(ulong guildId, ulong userId)
    {
        var cache = await permissions.GetCacheFor(guildId);
        return cache != null && cache.Permissions.Any(x => IsBlockRule(x, userId));
    }

    /// <summary>
    ///     Adds a rule that keeps the assistant from answering a member and posts a log with an unblock button.
    /// </summary>
    /// <param name="config">The server's AI settings.</param>
    /// <param name="member">The member to block.</param>
    /// <param name="reason">The reason the assistant gave.</param>
    /// <returns>A task that completes when the rule is saved and logged.</returns>
    public async Task BlockAsync(GuildAiConfig config, SocketGuildUser member, string reason)
    {
        var trimmed = reason.Length > MaxReasonLength ? reason[..MaxReasonLength] : reason;
        if (!await HasBlockAsync(config.GuildId, member.Id))
            await permissions.AddPermissions(config.GuildId, new Permission1
            {
                PrimaryTarget = (int)PrimaryPermissionType.User,
                PrimaryTargetId = member.Id,
                SecondaryTarget = (int)SecondaryPermissionType.Command,
                SecondaryTargetName = PermissionName,
                State = false,
                DateAdded = DateTime.UtcNow
            });

        if (member.Guild.GetTextChannel(config.TranscriptChannelId) is not { } channel)
            return;

        var embed = new EmbedBuilder()
            .WithErrorColor()
            .WithTitle(strings.AiBlockTitle(config.GuildId))
            .WithDescription(strings.AiBlockDescription(config.GuildId, member.Mention, member.Id))
            .AddField(strings.AiBlockReason(config.GuildId), trimmed)
            .WithCurrentTimestamp()
            .Build();
        var components = new ComponentBuilder()
            .WithButton(strings.AiBlockLift(config.GuildId), $"{LiftButtonPrefix}{member.Id}", ButtonStyle.Secondary)
            .Build();

        try
        {
            await channel.SendMessageAsync(embed: embed, components: components,
                allowedMentions: AllowedMentions.None);
        }
        catch (Discord.Net.HttpException ex)
        {
            logger.LogWarning(ex, "Could not log an AI block in {GuildId}", config.GuildId);
        }
    }

    /// <summary>
    ///     Removes every rule that blocks a member from the AI chat.
    /// </summary>
    /// <param name="guildId">The server's ID.</param>
    /// <param name="userId">The member's user ID.</param>
    /// <returns>True when the member was blocked.</returns>
    public async Task<bool> UnblockAsync(ulong guildId, ulong userId)
    {
        var cache = await permissions.GetCacheFor(guildId);
        if (cache == null)
            return false;

        var positions = cache.Permissions
            .OrderBy(x => x.Index)
            .Select((perm, position) => (perm, position))
            .Where(x => IsBlockRule(x.perm, userId))
            .Select(x => x.position)
            .OrderDescending()
            .ToList();

        foreach (var position in positions)
            await permissions.RemovePerm(guildId, position);

        return positions.Count > 0;
    }

    private static bool IsBlockRule(Permission1 perm, ulong userId)
    {
        return IsAiRule(perm) && !perm.State && perm.PrimaryTarget == (int)PrimaryPermissionType.User &&
               perm.PrimaryTargetId == userId;
    }
}
