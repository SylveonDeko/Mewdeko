using DataModel;

namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     Limits and copying for role request settings, kept free of Discord and database code.
/// </summary>
public static class RoleRequestRules
{
    /// <summary>
    ///     The most channels a server can list.
    /// </summary>
    public const int MaxChannels = 200;

    /// <summary>
    ///     The most keywords one role can have.
    /// </summary>
    public const int MaxKeywordsPerRole = 20;

    /// <summary>
    ///     The longest keyword, in characters.
    /// </summary>
    public const int MaxKeywordLength = 40;

    /// <summary>
    ///     The longest embed title, in characters.
    /// </summary>
    public const int MaxTitleLength = 256;

    /// <summary>
    ///     The longest embed description, in characters.
    /// </summary>
    public const int MaxDescriptionLength = 2000;

    /// <summary>
    ///     Splits a stored space separated list of IDs.
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <returns>The distinct IDs.</returns>
    public static List<ulong> ParseIds(string? value)
    {
        return (value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => ulong.TryParse(x, out var id) ? id : 0)
            .Where(x => x != 0)
            .Distinct()
            .ToList();
    }

    /// <summary>
    ///     Joins IDs into the stored space separated form.
    /// </summary>
    /// <param name="ids">The IDs.</param>
    /// <returns>The stored value.</returns>
    public static string JoinIds(IEnumerable<ulong> ids)
    {
        return string.Join(' ', ids.Distinct().Take(MaxChannels));
    }

    /// <summary>
    ///     Gets the limits from a server's settings.
    /// </summary>
    /// <param name="setting">The settings.</param>
    /// <returns>The limits the limiter applies.</returns>
    public static RoleRequestLimits LimitsOf(RoleRequestSetting setting)
    {
        return new RoleRequestLimits(setting.CooldownSeconds, setting.ChannelCapPerMinute, setting.BackoffThreshold,
            setting.BackoffWindowSeconds, setting.BackoffSeconds);
    }

    /// <summary>
    ///     Copies a settings row.
    /// </summary>
    /// <param name="source">The row to copy.</param>
    /// <returns>The copy.</returns>
    public static RoleRequestSetting Clone(RoleRequestSetting source)
    {
        return new RoleRequestSetting
        {
            Id = source.Id,
            GuildId = source.GuildId,
            Enabled = source.Enabled,
            UseSelfAssignable = source.UseSelfAssignable,
            UseRoleMenus = source.UseRoleMenus,
            UseReactionRoles = source.UseReactionRoles,
            UseOnboarding = source.UseOnboarding,
            ChannelIds = source.ChannelIds,
            CooldownSeconds = source.CooldownSeconds,
            ChannelCapPerMinute = source.ChannelCapPerMinute,
            BackoffThreshold = source.BackoffThreshold,
            BackoffWindowSeconds = source.BackoffWindowSeconds,
            BackoffSeconds = source.BackoffSeconds,
            MinMemberAgeMinutes = source.MinMemberAgeMinutes,
            ReplyWhenNotAssignable = source.ReplyWhenNotAssignable,
            DeleteAfterSeconds = source.DeleteAfterSeconds,
            EmbedTitle = source.EmbedTitle,
            EmbedDescription = source.EmbedDescription,
            EmbedColor = source.EmbedColor,
            IdeaChannelId = source.IdeaChannelId,
            UseAi = source.UseAi,
            DateAdded = source.DateAdded
        };
    }

    /// <summary>
    ///     Brings every number and text in the settings inside its allowed range.
    /// </summary>
    /// <param name="setting">The settings, changed in place.</param>
    public static void Clamp(RoleRequestSetting setting)
    {
        setting.CooldownSeconds = Math.Clamp(setting.CooldownSeconds, 0, 3600);
        setting.ChannelCapPerMinute = Math.Clamp(setting.ChannelCapPerMinute, 0, 60);
        setting.BackoffThreshold = Math.Clamp(setting.BackoffThreshold, 0, 20);
        setting.BackoffWindowSeconds = Math.Clamp(setting.BackoffWindowSeconds, 10, 3600);
        setting.BackoffSeconds = Math.Clamp(setting.BackoffSeconds, 30, 86400);
        setting.MinMemberAgeMinutes = Math.Clamp(setting.MinMemberAgeMinutes, 0, 43200);
        setting.DeleteAfterSeconds = Math.Clamp(setting.DeleteAfterSeconds, 0, 3600);
        setting.ChannelIds = JoinIds(ParseIds(setting.ChannelIds));
        setting.EmbedTitle = Trim(setting.EmbedTitle, MaxTitleLength);
        setting.EmbedDescription = Trim(setting.EmbedDescription, MaxDescriptionLength);
        setting.EmbedColor = setting.EmbedColor is { } color ? Math.Clamp(color, 0, 0xFFFFFF) : null;
    }

    /// <summary>
    ///     Cleans a list of keywords: normalized, without filler only phrases, unique, and within the limits.
    /// </summary>
    /// <param name="keywords">The keywords as entered.</param>
    /// <returns>The keywords to store.</returns>
    public static List<string> CleanKeywords(IEnumerable<string?> keywords)
    {
        var cleaned = new List<string>();
        foreach (var keyword in keywords)
        {
            var words = RoleRequestText.Tokenize(keyword);
            if (words.Length == 0 || words.All(RoleRequestText.Stopwords.Contains))
                continue;

            var text = string.Join(' ', words);
            if (text.Length > MaxKeywordLength || cleaned.Contains(text))
                continue;

            cleaned.Add(text);
            if (cleaned.Count >= MaxKeywordsPerRole)
                break;
        }

        return cleaned;
    }

    private static string? Trim(string? value, int length)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length > length ? trimmed[..length] : trimmed;
    }
}
