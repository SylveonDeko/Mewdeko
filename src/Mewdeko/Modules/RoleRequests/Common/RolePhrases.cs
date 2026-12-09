namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     What a member is asking for.
/// </summary>
public enum RoleRequestIntent
{
    /// <summary>
    ///     Nothing that looks like a request.
    /// </summary>
    None,

    /// <summary>
    ///     The member wants a role.
    /// </summary>
    Get,

    /// <summary>
    ///     The member wants a role taken off.
    /// </summary>
    Remove
}

/// <summary>
///     The phrasings of one language. Phrases are written the way they read after normalization, with contractions
///     spelled out, so "i dont want" is matched by "i do not want".
/// </summary>
/// <param name="Language">The language code.</param>
/// <param name="Get">Phrases that ask for a role.</param>
/// <param name="Remove">Phrases that ask for a role to be removed.</param>
/// <param name="ReportedSpeech">Words that, just before a phrase, mean someone else is being talked about.</param>
/// <param name="FollowWords">Words that may directly follow a role name in a real request.</param>
public sealed record RolePhraseSet(
    string Language,
    IReadOnlyList<string> Get,
    IReadOnlyList<string> Remove,
    IReadOnlyList<string> ReportedSpeech,
    IReadOnlyList<string> FollowWords);

/// <summary>
///     The phrase lists the role request matcher uses. Another language is one more set added to <see cref="All" />.
/// </summary>
public static class RolePhrases
{
    /// <summary>
    ///     English phrasings.
    /// </summary>
    public static readonly RolePhraseSet English = new(
        "en",
        [
            "how do i get", "how can i get", "how would i get", "how could i get", "how should i get",
            "how do you get", "how can you get", "how to get", "where do i get", "where can i get",
            "can i have", "can i get", "can i please have", "can i please get", "could i have", "could i get",
            "may i have", "may i get", "give me", "can you give me", "could you give me", "get me", "i want",
            "i would like", "id like", "i need", "add me to", "assign me", "assign me to"
        ],
        [
            "how do i remove", "how can i remove", "how would i remove", "how to remove", "how do i get rid of",
            "how can i get rid of", "how do i take off", "take away", "take off", "take me off", "take me out of",
            "remove my", "remove me from", "can i remove", "could i remove", "get rid of", "i do not want",
            "i no longer want", "i do not need", "i want to remove", "i want to get rid of"
        ],
        [
            "he", "she", "they", "him", "her", "them", "his", "their", "theirs", "hers", "said", "says", "say",
            "asked", "asks", "ask", "told", "tell", "tells", "wondering", "wonders", "wonder", "whether", "if",
            "someone", "somebody"
        ],
        [
            "role", "roles", "rank", "ranks", "please", "pls", "plz", "thanks", "thank", "thx", "ty", "and", "or",
            "too", "also", "here", "now", "again", "back", "in", "on", "for", "as", "with"
        ]);

    /// <summary>
    ///     Every language the matcher listens for.
    /// </summary>
    public static IReadOnlyList<RolePhraseSet> All { get; } = [English];
}
