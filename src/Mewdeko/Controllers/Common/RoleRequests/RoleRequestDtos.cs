namespace Mewdeko.Controllers.Common.RoleRequests;

/// <summary>
///     A guild's role request settings, as read and as written.
/// </summary>
public class RoleRequestSettingsDto
{
    /// <summary>
    ///     Whether role requests are on.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    ///     Whether self assignable roles can be requested.
    /// </summary>
    public bool UseSelfAssignable { get; set; } = true;

    /// <summary>
    ///     Whether roles in active role menus can be requested.
    /// </summary>
    public bool UseRoleMenus { get; set; } = true;

    /// <summary>
    ///     Whether reaction roles can be requested.
    /// </summary>
    public bool UseReactionRoles { get; set; } = true;

    /// <summary>
    ///     Whether roles from server onboarding can be requested.
    /// </summary>
    public bool UseOnboarding { get; set; } = true;

    /// <summary>
    ///     The channels the bot listens in.
    /// </summary>
    public List<ulong> ChannelIds { get; set; } = [];

    /// <summary>
    ///     Seconds a member waits between replies, 0 for none.
    /// </summary>
    public int CooldownSeconds { get; set; } = 30;

    /// <summary>
    ///     The most replies a channel gets per minute, 0 for no cap.
    /// </summary>
    public int ChannelCapPerMinute { get; set; } = 5;

    /// <summary>
    ///     Requests inside the window that put a member in backoff, 0 for never.
    /// </summary>
    public int BackoffThreshold { get; set; } = 3;

    /// <summary>
    ///     Seconds that requests are counted over.
    /// </summary>
    public int BackoffWindowSeconds { get; set; } = 120;

    /// <summary>
    ///     Seconds a member in backoff is ignored.
    /// </summary>
    public int BackoffSeconds { get; set; } = 600;

    /// <summary>
    ///     Minutes a member must have been in the server before the bot answers them.
    /// </summary>
    public int MinMemberAgeMinutes { get; set; }

    /// <summary>
    ///     Whether the bot says so when a requested role is not one members can give themselves.
    /// </summary>
    public bool ReplyWhenNotAssignable { get; set; }

    /// <summary>
    ///     Seconds before a reply deletes itself, 0 to keep it.
    /// </summary>
    public int DeleteAfterSeconds { get; set; } = 60;

    /// <summary>
    ///     The embed title, or null for the default.
    /// </summary>
    public string? EmbedTitle { get; set; }

    /// <summary>
    ///     The embed description, or null for the default.
    /// </summary>
    public string? EmbedDescription { get; set; }

    /// <summary>
    ///     The embed color as an RGB number, or null for the server color.
    /// </summary>
    public int? EmbedColor { get; set; }

    /// <summary>
    ///     The staff channel that receives ideas for new roles, or null to ignore them.
    /// </summary>
    public ulong? IdeaChannelId { get; set; }

    /// <summary>
    ///     Whether the server's Anthropic model picks a role when a message describes one without naming it.
    /// </summary>
    public bool UseAi { get; set; }

    /// <summary>
    ///     Whether the server has an Anthropic key and model saved in its AI chat settings. Read only.
    /// </summary>
    public bool AiAvailable { get; set; }
}

/// <summary>
///     A role members can request, with its keywords and suggested ones.
/// </summary>
public class RoleRequestRoleDto
{
    /// <summary>
    ///     The role ID.
    /// </summary>
    public ulong RoleId { get; set; }

    /// <summary>
    ///     The role name.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    ///     The role position.
    /// </summary>
    public int Position { get; set; }

    /// <summary>
    ///     Where the role comes from: selfAssignable, roleMenu, reactionRole or onboarding.
    /// </summary>
    public List<string> Sources { get; set; } = [];

    /// <summary>
    ///     The keywords saved for the role.
    /// </summary>
    public List<string> Keywords { get; set; } = [];

    /// <summary>
    ///     Keywords that could be added. Nothing is saved until one is accepted.
    /// </summary>
    public List<string> Suggestions { get; set; } = [];
}

/// <summary>
///     The keywords to save for a role.
/// </summary>
public class RoleRequestKeywordsDto
{
    /// <summary>
    ///     The keywords. They replace the ones saved.
    /// </summary>
    public List<string> Keywords { get; set; } = [];
}
