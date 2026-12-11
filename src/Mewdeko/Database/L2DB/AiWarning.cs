#nullable enable

using LinqToDB.Mapping;

namespace DataModel;

/// <summary>
///     Represents a warning the AI assistant gave a member who abused it.
/// </summary>
[Table("AiWarnings")]
public class AiWarning
{
    /// <summary>
    ///     Gets or sets the warning's ID.
    /// </summary>
    [Column("Id", IsPrimaryKey = true, IsIdentity = true, SkipOnInsert = true, SkipOnUpdate = true)]
    public int Id { get; set; }

    /// <summary>
    ///     Gets or sets the server's ID.
    /// </summary>
    [Column("GuildId")]
    public ulong GuildId { get; set; }

    /// <summary>
    ///     Gets or sets the member's user ID.
    /// </summary>
    [Column("UserId")]
    public ulong UserId { get; set; }

    /// <summary>
    ///     Gets or sets the reason the assistant gave.
    /// </summary>
    [Column("Reason", CanBeNull = false)]
    public string Reason { get; set; } = "";

    /// <summary>
    ///     Gets or sets when the warning was given.
    /// </summary>
    [Column("DateAdded")]
    public DateTime DateAdded { get; set; }
}
