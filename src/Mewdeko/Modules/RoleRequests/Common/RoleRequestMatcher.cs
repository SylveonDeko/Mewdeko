namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     A message that holds a request phrase, before any roles are looked for.
/// </summary>
/// <param name="Intent">Whether the member wants a role or wants it removed.</param>
/// <param name="Tokens">The message words.</param>
/// <param name="End">The index just after the request phrase.</param>
public sealed record RoleRequestIntentMatch(RoleRequestIntent Intent, string[] Tokens, int End);

/// <summary>
///     The roles a request message names.
/// </summary>
/// <param name="Intent">Whether the member wants the roles or wants them removed.</param>
/// <param name="AllowedRoleIds">Roles members can give themselves, in message order.</param>
/// <param name="BlockedRoleIds">Roles named that members cannot give themselves, in message order.</param>
public sealed record RoleRequestAnalysis(
    RoleRequestIntent Intent,
    IReadOnlyList<ulong> AllowedRoleIds,
    IReadOnlyList<ulong> BlockedRoleIds)
{
    /// <summary>
    ///     Gets whether the message names any role at all.
    /// </summary>
    public bool HasRoles => AllowedRoleIds.Count > 0 || BlockedRoleIds.Count > 0;
}

/// <summary>
///     Turns a chat message into a role request. Everything here is deterministic and allocation light, so it can run
///     on every message in an enabled channel.
/// </summary>
public sealed class RoleRequestMatcher
{
    /// <summary>
    ///     The longest message, in characters, that is looked at.
    /// </summary>
    public const int MaxMessageLength = 300;

    private const int MinTokens = 3;
    private const int MaxTokens = 60;
    private const int MaxFirstGap = 8;
    private const int MaxLaterGap = 4;
    private const int MaxSuggestedWords = 4;

    private readonly RoleIntentDetector detector;
    private readonly HashSet<string> followWords;
    private readonly HashSet<string> roleWords;
    private readonly HashSet<string> suggestFillers;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RoleRequestMatcher" /> class.
    /// </summary>
    /// <param name="sets">The phrase sets to listen for.</param>
    public RoleRequestMatcher(IReadOnlyList<RolePhraseSet> sets)
    {
        detector = new RoleIntentDetector(sets);
        followWords = sets.SelectMany(x => x.FollowWords).ToHashSet();
        roleWords = sets.SelectMany(x => x.RoleWords).ToHashSet();
        suggestFillers = sets.SelectMany(x => x.SuggestFillers).ToHashSet();
    }

    /// <summary>
    ///     The matcher for every supported language.
    /// </summary>
    public static RoleRequestMatcher Default { get; } = new(RolePhrases.All);

    /// <summary>
    ///     Looks for a request phrase in a message.
    /// </summary>
    /// <param name="content">The raw message text.</param>
    /// <returns>The phrase found, or null when the message is not a request.</returns>
    public RoleRequestIntentMatch? DetectIntent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length > MaxMessageLength)
            return null;

        var tokens = RoleRequestText.Tokenize(RoleRequestText.StripQuoted(content));
        if (tokens.Length is < MinTokens or > MaxTokens)
            return null;

        var found = detector.Detect(tokens);
        return found.Intent == RoleRequestIntent.None
            ? null
            : new RoleRequestIntentMatch(found.Intent, tokens, found.End);
    }

    /// <summary>
    ///     Reads the name of a proposed role, the words between the proposal phrase and the word "role", so "could we
    ///     add a stargazing role" gives "stargazing". A name holds one to four words and no filler such as "me" or "to".
    /// </summary>
    /// <param name="request">The proposal phrase found by <see cref="DetectIntent" />.</param>
    /// <returns>The proposed name in lower case, or null when the message does not name one.</returns>
    public string? FindSuggestedName(RoleRequestIntentMatch request)
    {
        var tokens = request.Tokens;
        var start = request.End;
        while (start < tokens.Length && suggestFillers.Contains(tokens[start]))
            start++;

        var end = start;
        while (end < tokens.Length && !roleWords.Contains(tokens[end]))
            end++;

        var length = end - start;
        if (end == tokens.Length || length is < 1 or > MaxSuggestedWords)
            return null;

        var name = tokens[start..end];
        return name.Any(RoleRequestText.Stopwords.Contains) ? null : string.Join(' ', name);
    }

    /// <summary>
    ///     Finds the roles a request names in the words after its phrase. A name counts only when it is whole words,
    ///     close to the phrase, and followed by the end of the message or a word that can follow a role name, so
    ///     "i want orange juice" is not a request for an Orange role.
    /// </summary>
    /// <param name="request">The request phrase found by <see cref="DetectIntent" />.</param>
    /// <param name="index">The role names to look for.</param>
    /// <returns>The roles named, or null when none are.</returns>
    public RoleRequestAnalysis? FindRoles(RoleRequestIntentMatch request, RoleNameIndex index)
    {
        var tokens = request.Tokens;
        var spans = index.Find(tokens, request.End, tokens.Length);
        if (spans.Count == 0)
            return null;

        var allowed = new List<ulong>();
        var blocked = new List<ulong>();
        var cursor = request.End;
        var maxGap = MaxFirstGap;

        for (var i = 0; i < spans.Count; i++)
        {
            var span = spans[i];
            if (span.Start - cursor > maxGap)
                break;

            var nextStartsHere = i + 1 < spans.Count && spans[i + 1].Start == span.End;
            if (span.End < tokens.Length && !nextStartsHere && !followWords.Contains(tokens[span.End]))
                continue;

            if (span.AllowedRoleIds.Count > 0)
            {
                foreach (var id in span.AllowedRoleIds.Where(id => !allowed.Contains(id)))
                    allowed.Add(id);
            }
            else
            {
                foreach (var id in span.BlockedRoleIds.Where(id => !blocked.Contains(id)))
                    blocked.Add(id);
            }

            cursor = span.End;
            maxGap = MaxLaterGap;
        }

        return allowed.Count == 0 && blocked.Count == 0
            ? null
            : new RoleRequestAnalysis(request.Intent, allowed, blocked);
    }

    /// <summary>
    ///     Reads a message start to finish.
    /// </summary>
    /// <param name="content">The raw message text.</param>
    /// <param name="index">The role names to look for.</param>
    /// <returns>The request, or null when the message is not a request for a known role.</returns>
    public RoleRequestAnalysis? Analyze(string? content, RoleNameIndex index)
    {
        var request = DetectIntent(content);
        return request is null ? null : FindRoles(request, index);
    }
}
