using LinqToDB.Mapping;

#pragma warning disable 1573, 1591
#nullable enable

namespace DataModel;

[Table("LogSourceRoutes")]
public class LogSourceRoute
{
    [Column("Id", IsPrimaryKey = true, IsIdentity = true, SkipOnInsert = true, SkipOnUpdate = true)]
    public int Id { get; set; }

    [Column("GuildId")]
    public ulong GuildId { get; set; }

    [Column("SourceId")]
    public ulong SourceId { get; set; }

    [Column("LogChannelId")]
    public ulong LogChannelId { get; set; }

    [Column("DateAdded")]
    public DateTime? DateAdded { get; set; }
}
