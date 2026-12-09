namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     A role the matcher can recognize in a message.
/// </summary>
/// <param name="RoleId">The role ID.</param>
/// <param name="Name">The role name.</param>
/// <param name="Keywords">Extra phrases that also match the role.</param>
/// <param name="Allowed">Whether members can give themselves the role.</param>
public sealed record RoleCandidate(ulong RoleId, string Name, IReadOnlyCollection<string> Keywords, bool Allowed);

/// <summary>
///     A role name or keyword found in a message.
/// </summary>
/// <param name="Start">The index of the first word.</param>
/// <param name="End">The index just after the last word, including a trailing "role" or "roles".</param>
/// <param name="AllowedRoleIds">Roles members can give themselves that the words name.</param>
/// <param name="BlockedRoleIds">Roles the words name that members cannot give themselves.</param>
public sealed record RoleSpan(int Start, int End, IReadOnlyList<ulong> AllowedRoleIds,
    IReadOnlyList<ulong> BlockedRoleIds);

/// <summary>
///     Finds role names and keywords in tokenized text. Matching is on whole words and the longest phrase wins.
/// </summary>
public sealed class RoleNameIndex
{
    private static readonly string[] RoleWords = ["role", "roles"];

    private readonly Dictionary<string, PhraseEntry[]> byFirstWord;

    private RoleNameIndex(Dictionary<string, PhraseEntry[]> byFirstWord, int phraseCount)
    {
        this.byFirstWord = byFirstWord;
        PhraseCount = phraseCount;
    }

    /// <summary>
    ///     An index that matches nothing.
    /// </summary>
    public static RoleNameIndex Empty { get; } = new([], 0);

    /// <summary>
    ///     Gets how many distinct phrases the index holds.
    /// </summary>
    public int PhraseCount { get; }

    /// <summary>
    ///     Builds an index from roles. A trailing "role" or "roles" in a name or keyword is optional, and phrases made of
    ///     filler words only are left out.
    /// </summary>
    /// <param name="candidates">The roles to index.</param>
    /// <returns>The index.</returns>
    public static RoleNameIndex Build(IEnumerable<RoleCandidate> candidates)
    {
        var phrases = new Dictionary<string, PhraseBuilder>();
        foreach (var candidate in candidates)
        {
            AddPhrase(phrases, candidate.Name, candidate);
            foreach (var keyword in candidate.Keywords)
                AddPhrase(phrases, keyword, candidate);
        }

        var grouped = new Dictionary<string, List<PhraseEntry>>();
        foreach (var phrase in phrases.Values)
        {
            if (!grouped.TryGetValue(phrase.Words[0], out var list))
                grouped[phrase.Words[0]] = list = [];
            list.Add(new PhraseEntry(phrase.Words, [.. phrase.Allowed], [.. phrase.Blocked]));
        }

        var result = grouped.ToDictionary(x => x.Key, x => x.Value.OrderByDescending(e => e.Words.Length).ToArray());
        return new RoleNameIndex(result, phrases.Count);
    }

    /// <summary>
    ///     Finds the role names in a range of words. Overlapping matches resolve to the longest, then the earliest.
    /// </summary>
    /// <param name="tokens">The words.</param>
    /// <param name="start">The first word to look at.</param>
    /// <param name="end">The index just after the last word to look at.</param>
    /// <returns>The matches in message order.</returns>
    public IReadOnlyList<RoleSpan> Find(IReadOnlyList<string> tokens, int start, int end)
    {
        if (byFirstWord.Count == 0)
            return [];

        end = Math.Min(end, tokens.Count);
        var found = new List<(int Start, int Length, PhraseEntry Entry)>();
        for (var i = Math.Max(0, start); i < end; i++)
        {
            if (!byFirstWord.TryGetValue(tokens[i], out var entries))
                continue;

            foreach (var entry in entries)
            {
                if (i + entry.Words.Length > end || !Matches(tokens, i, entry.Words))
                    continue;
                found.Add((i, entry.Words.Length, entry));
            }
        }

        if (found.Count == 0)
            return [];

        var accepted = new List<(int Start, int End, PhraseEntry Entry, int Length)>();
        foreach (var candidate in found.OrderByDescending(x => x.Length).ThenBy(x => x.Start))
        {
            var candidateEnd = candidate.Start + candidate.Length;
            if (accepted.Any(a => candidate.Start < a.End && a.Start < candidateEnd))
                continue;
            accepted.Add((candidate.Start, candidateEnd, candidate.Entry, candidate.Length));
        }

        var spans = new List<RoleSpan>();
        foreach (var match in accepted.OrderBy(x => x.Start))
        {
            var spanEnd = match.End;
            while (spanEnd < end && RoleWords.Contains(tokens[spanEnd]))
                spanEnd++;

            spans.Add(new RoleSpan(match.Start, spanEnd, match.Entry.Allowed, match.Entry.Blocked));
        }

        return spans;
    }

    private static void AddPhrase(Dictionary<string, PhraseBuilder> phrases, string text, RoleCandidate candidate)
    {
        var words = RoleRequestText.Tokenize(text);
        while (words.Length > 1 && RoleWords.Contains(words[^1]))
            words = words[..^1];

        if (words.Length == 0 || words.All(RoleRequestText.Stopwords.Contains))
            return;

        var key = string.Join(' ', words);
        if (!phrases.TryGetValue(key, out var builder))
            phrases[key] = builder = new PhraseBuilder(words);

        var target = candidate.Allowed ? builder.Allowed : builder.Blocked;
        if (!target.Contains(candidate.RoleId))
            target.Add(candidate.RoleId);
    }

    private static bool Matches(IReadOnlyList<string> tokens, int start, string[] words)
    {
        for (var i = 0; i < words.Length; i++)
        {
            if (!string.Equals(tokens[start + i], words[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private sealed class PhraseBuilder(string[] words)
    {
        public string[] Words { get; } = words;
        public List<ulong> Allowed { get; } = [];
        public List<ulong> Blocked { get; } = [];
    }

    private sealed record PhraseEntry(string[] Words, ulong[] Allowed, ulong[] Blocked);
}
