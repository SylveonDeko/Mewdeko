using DataModel;

namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     A guild's role request settings with the channel list ready to look up.
/// </summary>
public sealed class RoleRequestConfig
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="RoleRequestConfig" /> class.
    /// </summary>
    /// <param name="row">The settings row.</param>
    public RoleRequestConfig(RoleRequestSetting row)
    {
        Row = row;
        Channels = RoleRequestRules.ParseIds(row.ChannelIds).ToHashSet();
    }

    /// <summary>
    ///     Gets the settings row.
    /// </summary>
    public RoleRequestSetting Row { get; }

    /// <summary>
    ///     Gets the channels the bot listens in.
    /// </summary>
    public HashSet<ulong> Channels { get; }
}
