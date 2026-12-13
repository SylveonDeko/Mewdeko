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

    /// <summary>
    ///     Builds the question text from a message and the messages forwarded in it.
    /// </summary>
    /// <param name="content">The text the member typed.</param>
    /// <param name="forwarded">The text of each forwarded message.</param>
    /// <param name="images">How many attached images the model is shown.</param>
    /// <returns>The question, or an empty string when the message has nothing to answer.</returns>
    public static string Question(string? content, IEnumerable<string?> forwarded, int images = 0)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(content))
            parts.Add(content.Trim());
        parts.AddRange(forwarded
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Select(text => $"Forwarded message:\n{text!.Trim()}"));
        if (images > 0)
            parts.Add($"Attached images: {images}");
        return string.Join("\n\n", parts);
    }

    /// <summary>
    ///     Picks the attachments the model can look at.
    /// </summary>
    /// <param name="attachments">The content type and address of each attachment.</param>
    /// <returns>The addresses of up to four images.</returns>
    public static List<string> ImageUrls(IEnumerable<(string? ContentType, string? Url)> attachments)
    {
        string[] types = ["image/jpeg", "image/png", "image/gif", "image/webp"];
        return attachments
            .Where(a => !string.IsNullOrWhiteSpace(a.Url) && a.ContentType != null &&
                        types.Contains(a.ContentType.Split(';')[0].Trim().ToLowerInvariant()))
            .Select(a => a.Url!)
            .Take(4)
            .ToList();
    }
}
