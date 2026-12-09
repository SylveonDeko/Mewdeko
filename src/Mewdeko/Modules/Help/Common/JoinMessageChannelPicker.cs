namespace Mewdeko.Modules.Help.Common;

/// <summary>
///     A text channel the bot could post the join message in.
/// </summary>
/// <param name="Id">The channel id.</param>
/// <param name="Position">The channel's position in the guild.</param>
/// <param name="CanPost">Whether the bot can view the channel, send messages and embed links there.</param>
public readonly record struct JoinMessageChannelCandidate(ulong Id, int Position, bool CanPost);

/// <summary>
///     Chooses the channel for the join message when it cannot be sent to the inviter.
/// </summary>
public static class JoinMessageChannelPicker
{
    /// <summary>
    ///     Picks the system channel when the bot can post there, otherwise the first channel by position it can post in.
    /// </summary>
    /// <param name="systemChannelId">The guild's system channel id, or null when it has none.</param>
    /// <param name="candidates">The guild's text channels.</param>
    /// <returns>The channel id, or null when there is no usable channel.</returns>
    public static ulong? Pick(ulong? systemChannelId, IEnumerable<JoinMessageChannelCandidate> candidates)
    {
        var usable = candidates.Where(x => x.CanPost).ToList();

        if (systemChannelId is { } systemId && usable.Any(x => x.Id == systemId))
            return systemId;

        return usable
            .OrderBy(x => x.Position)
            .ThenBy(x => x.Id)
            .Select(x => (ulong?)x.Id)
            .FirstOrDefault();
    }
}
