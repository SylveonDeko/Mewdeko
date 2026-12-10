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
    Remove,

    /// <summary>
    ///     The member wants to know which roles they can pick.
    /// </summary>
    ListAvailable,

    /// <summary>
    ///     The member wants to know which of those roles they hold.
    /// </summary>
    ListMine,

    /// <summary>
    ///     The member proposes a role the server does not have.
    /// </summary>
    Suggest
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
    IReadOnlyList<string> FollowWords)
{
    /// <summary>
    ///     Gets the phrases that ask which roles can be picked.
    /// </summary>
    public IReadOnlyList<string> ListAvailable { get; init; } = [];

    /// <summary>
    ///     Gets the phrases that ask which roles the member holds.
    /// </summary>
    public IReadOnlyList<string> ListMine { get; init; } = [];

    /// <summary>
    ///     Gets the phrases that open a proposal for a new role, such as "could we add" in "could we add a Stargazing
    ///     role".
    /// </summary>
    public IReadOnlyList<string> Suggest { get; init; } = [];

    /// <summary>
    ///     Gets the words skipped between a proposal phrase and the role's name.
    /// </summary>
    public IReadOnlyList<string> SuggestFillers { get; init; } = [];

    /// <summary>
    ///     Gets the words that end a proposed role's name.
    /// </summary>
    public IReadOnlyList<string> RoleWords { get; init; } = [];
}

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
        ])
    {
        ListAvailable =
        [
            "what roles can i get", "what roles can i pick", "what roles can i have", "what roles can i choose",
            "what roles are there", "what roles are available", "what roles do you have", "which roles can i get",
            "which roles can i pick", "which roles can i have", "which roles can i choose", "which roles are there",
            "which roles are available", "list the roles", "show me the roles"
        ],
        ListMine =
        [
            "what roles do i have", "which roles do i have", "what roles have i got", "what are my roles",
            "list my roles", "show my roles", "show me my roles"
        ],
        Suggest =
        [
            "can we have", "could we have", "can we get", "could we get", "can we add", "could we add", "can you add",
            "could you add", "can you make", "could you make", "please add", "we should have", "there should be",
            "you should add"
        ],
        SuggestFillers = ["a", "an", "the", "new"],
        RoleWords = ["role"]
    };

    /// <summary>
    ///     Every language the matcher listens for.
    /// </summary>
    public static IReadOnlyList<RolePhraseSet> All { get; } = [English];
}
