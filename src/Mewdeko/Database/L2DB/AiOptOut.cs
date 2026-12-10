#nullable enable

using LinqToDB.Mapping;

namespace DataModel;

/// <summary>
///     Represents a member who opted out of AI lookups in every server.
/// </summary>
[Table("AiOptOuts")]
public class AiOptOut
{
    /// <summary>
    ///     Gets or sets the member's user ID.
    /// </summary>
    [Column("UserId", IsPrimaryKey = true)]
    public ulong UserId { get; set; }

    /// <summary>
    ///     Gets or sets when the member opted out.
    /// </summary>
    [Column("DateAdded")]
    public DateTime DateAdded { get; set; }
}
