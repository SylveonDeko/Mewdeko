namespace Mewdeko.Modules.Administration.Common;

/// <summary>
///     Picks the log channel for an event from the channel it happened in.
/// </summary>
public static class LogSourceRoutes
{
    /// <summary>
    ///     Finds the routed log channel, checking the channel first, then its parent, then its category.
    /// </summary>
    /// <param name="routes">The log channel for each routed channel or category.</param>
    /// <param name="channelId">The channel the event happened in.</param>
    /// <param name="parentId">The channel a thread belongs to.</param>
    /// <param name="categoryId">The category the channel sits in.</param>
    /// <returns>The routed log channel, or null when nothing matches.</returns>
    public static ulong? Resolve(IReadOnlyDictionary<ulong, ulong>? routes, ulong channelId, ulong? parentId,
        ulong? categoryId)
    {
        if (routes is null || routes.Count == 0)
            return null;

        if (routes.TryGetValue(channelId, out var direct))
            return direct;

        if (parentId is { } parent && routes.TryGetValue(parent, out var viaParent))
            return viaParent;

        return categoryId is { } category && routes.TryGetValue(category, out var viaCategory) ? viaCategory : null;
    }
}
