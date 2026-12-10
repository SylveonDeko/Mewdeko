#nullable enable

using LinqToDB.Mapping;

namespace DataModel;

/// <summary>
///     Represents a guild's role request settings.
/// </summary>
[Table("RoleRequestSettings")]
public class RoleRequestSetting
{
    /// <summary>
    ///     Gets or sets the database row identifier.
    /// </summary>
    [Column("Id", IsPrimaryKey = true, IsIdentity = true, SkipOnInsert = true, SkipOnUpdate = true)]
    public int Id { get; set; }

    /// <summary>
    ///     Gets or sets the guild ID these settings belong to.
    /// </summary>
    [Column("GuildId")]
    public ulong GuildId { get; set; }

    /// <summary>
    ///     Gets or sets whether the guild has turned role requests on.
    /// </summary>
    [Column("Enabled")]
    public bool Enabled { get; set; }

    /// <summary>
    ///     Gets or sets whether self assignable roles can be requested.
    /// </summary>
    [Column("UseSelfAssignable")]
    public bool UseSelfAssignable { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether roles in active role menus can be requested.
    /// </summary>
    [Column("UseRoleMenus")]
    public bool UseRoleMenus { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether reaction roles can be requested.
    /// </summary>
    [Column("UseReactionRoles")]
    public bool UseReactionRoles { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether roles granted by server onboarding can be requested.
    /// </summary>
    [Column("UseOnboarding")]
    public bool UseOnboarding { get; set; } = true;

    /// <summary>
    ///     Gets or sets the space separated IDs of the channels the bot listens in.
    /// </summary>
    [Column("ChannelIds")]
    public string ChannelIds { get; set; } = "";

    /// <summary>
    ///     Gets or sets the seconds a member waits between replies, 0 for none.
    /// </summary>
    [Column("CooldownSeconds")]
    public int CooldownSeconds { get; set; } = 30;

    /// <summary>
    ///     Gets or sets the most replies one channel gets per minute, 0 for no cap.
    /// </summary>
    [Column("ChannelCapPerMinute")]
    public int ChannelCapPerMinute { get; set; } = 5;

    /// <summary>
    ///     Gets or sets how many requests inside the window put a member in backoff, 0 for never.
    /// </summary>
    [Column("BackoffThreshold")]
    public int BackoffThreshold { get; set; } = 3;

    /// <summary>
    ///     Gets or sets the length of the window in seconds that requests are counted in.
    /// </summary>
    [Column("BackoffWindowSeconds")]
    public int BackoffWindowSeconds { get; set; } = 120;

    /// <summary>
    ///     Gets or sets how many seconds a member in backoff is ignored.
    /// </summary>
    [Column("BackoffSeconds")]
    public int BackoffSeconds { get; set; } = 600;

    /// <summary>
    ///     Gets or sets the minutes a member must have been in the server before the bot answers them.
    /// </summary>
    [Column("MinMemberAgeMinutes")]
    public int MinMemberAgeMinutes { get; set; }

    /// <summary>
    ///     Gets or sets whether the bot says so when a requested role is not one members can give themselves.
    /// </summary>
    [Column("ReplyWhenNotAssignable")]
    public bool ReplyWhenNotAssignable { get; set; }

    /// <summary>
    ///     Gets or sets the seconds before a reply deletes itself, 0 to keep it.
    /// </summary>
    [Column("DeleteAfterSeconds")]
    public int DeleteAfterSeconds { get; set; } = 60;

    /// <summary>
    ///     Gets or sets the embed title, or null for the default.
    /// </summary>
    [Column("EmbedTitle")]
    public string? EmbedTitle { get; set; }

    /// <summary>
    ///     Gets or sets the embed description, or null for the default.
    /// </summary>
    [Column("EmbedDescription")]
    public string? EmbedDescription { get; set; }

    /// <summary>
    ///     Gets or sets the embed color as an RGB value, or null for the server color.
    /// </summary>
    [Column("EmbedColor")]
    public int? EmbedColor { get; set; }

    /// <summary>
    ///     Gets or sets the staff channel that receives ideas for new roles, or null to ignore them.
    /// </summary>
    [Column("IdeaChannelId")]
    public ulong? IdeaChannelId { get; set; }

    /// <summary>
    ///     Gets or sets whether the server's Anthropic model picks a role when a message describes one without
    ///     naming it.
    /// </summary>
    [Column("UseAi")]
    public bool UseAi { get; set; }

    /// <summary>
    ///     Gets or sets when the row was created.
    /// </summary>
    [Column("DateAdded")]
    public DateTime DateAdded { get; set; }
}

/// <summary>
///     Represents an extra keyword that also matches a role in role requests.
/// </summary>
[Table("RoleRequestKeywords")]
public class RoleRequestKeyword
{
    /// <summary>
    ///     Gets or sets the database row identifier.
    /// </summary>
    [Column("Id", IsPrimaryKey = true, IsIdentity = true, SkipOnInsert = true, SkipOnUpdate = true)]
    public int Id { get; set; }

    /// <summary>
    ///     Gets or sets the guild ID.
    /// </summary>
    [Column("GuildId")]
    public ulong GuildId { get; set; }

    /// <summary>
    ///     Gets or sets the role the keyword matches.
    /// </summary>
    [Column("RoleId")]
    public ulong RoleId { get; set; }

    /// <summary>
    ///     Gets or sets the keyword.
    /// </summary>
    [Column("Keyword")]
    public string Keyword { get; set; } = "";

    /// <summary>
    ///     Gets or sets when the keyword was added.
    /// </summary>
    [Column("DateAdded")]
    public DateTime DateAdded { get; set; }
}
