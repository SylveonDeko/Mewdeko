using DataModel;

namespace Mewdeko.Modules.Utility.Services;

/// <summary>
///     Picks the part of a stored conversation that is sent to the model.
/// </summary>
public static class AiHistory
{
    /// <summary>
    ///     Returns the newest messages in order, starting at a member's message.
    /// </summary>
    /// <param name="messages">The stored messages of one conversation.</param>
    /// <param name="limit">The most messages to keep.</param>
    public static List<AiMessage> Recent(IEnumerable<AiMessage> messages, int limit)
    {
        return messages
            .Where(m => m.Role != "system" && !string.IsNullOrWhiteSpace(m.Content))
            .OrderByDescending(m => m.Id)
            .Take(limit)
            .OrderBy(m => m.Id)
            .SkipWhile(m => m.Role != "user")
            .ToList();
    }
}
