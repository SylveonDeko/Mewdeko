namespace Mewdeko.Controllers.Common.Logging;

/// <summary>
///     A log channel chosen for the logs about one channel or category.
/// </summary>
public class LogSourceRouteModel
{
    /// <summary>
    ///     The channel or category the logs are about.
    /// </summary>
    public ulong SourceId { get; set; }

    /// <summary>
    ///     The channel the logs go to.
    /// </summary>
    public ulong LogChannelId { get; set; }
}

/// <summary>
///     Request model for replacing the log source routes.
/// </summary>
public class SetSourceRoutesRequest
{
    /// <summary>
    ///     The routes to keep.
    /// </summary>
    public List<LogSourceRouteModel> Routes { get; set; } = new();
}
