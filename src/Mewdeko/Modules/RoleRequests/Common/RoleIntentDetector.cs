namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     Where in a message a request phrase was found.
/// </summary>
/// <param name="Intent">Whether the member wants a role or wants it removed.</param>
/// <param name="Start">The index of the first word of the phrase.</param>
/// <param name="End">The index just after the last word of the phrase.</param>
public readonly record struct RoleIntentMatch(RoleRequestIntent Intent, int Start, int End);

/// <summary>
///     Finds "get" and "remove" phrases in a tokenized message.
/// </summary>
public sealed class RoleIntentDetector
{
    private const int ReportedSpeechWindow = 4;

    private readonly Dictionary<string, List<PhraseEntry>> byFirstWord = new();
    private readonly HashSet<string> reportedSpeech = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="RoleIntentDetector" /> class.
    /// </summary>
    /// <param name="sets">The phrase sets to listen for.</param>
    public RoleIntentDetector(IEnumerable<RolePhraseSet> sets)
    {
        foreach (var set in sets)
        {
            foreach (var phrase in set.Get)
                Add(phrase, RoleRequestIntent.Get);
            foreach (var phrase in set.Remove)
                Add(phrase, RoleRequestIntent.Remove);
            foreach (var phrase in set.ListAvailable)
                Add(phrase, RoleRequestIntent.ListAvailable);
            foreach (var phrase in set.ListMine)
                Add(phrase, RoleRequestIntent.ListMine);
            foreach (var phrase in set.Suggest)
                Add(phrase, RoleRequestIntent.Suggest);
            foreach (var word in set.ReportedSpeech)
                reportedSpeech.Add(word);
        }
    }

    /// <summary>
    ///     Finds the request phrase in a message. The longest phrase wins, then the earliest. A phrase that comes right
    ///     after a word such as "he" or "asked" is ignored because it is about someone else.
    /// </summary>
    /// <param name="tokens">The message words.</param>
    /// <returns>The phrase found, or an intent of none.</returns>
    public RoleIntentMatch Detect(IReadOnlyList<string> tokens)
    {
        var best = default(RoleIntentMatch);
        var bestLength = 0;

        for (var i = 0; i < tokens.Count; i++)
        {
            if (!byFirstWord.TryGetValue(tokens[i], out var entries))
                continue;

            foreach (var entry in entries)
            {
                var length = entry.Words.Length;
                if (length <= bestLength || i + length > tokens.Count || !Matches(tokens, i, entry.Words))
                    continue;
                if (IsReported(tokens, i))
                    continue;

                best = new RoleIntentMatch(entry.Intent, i, i + length);
                bestLength = length;
            }
        }

        return bestLength == 0 ? new RoleIntentMatch(RoleRequestIntent.None, 0, 0) : best;
    }

    private void Add(string phrase, RoleRequestIntent intent)
    {
        var words = RoleRequestText.Tokenize(phrase);
        if (words.Length == 0)
            return;

        if (!byFirstWord.TryGetValue(words[0], out var list))
            byFirstWord[words[0]] = list = [];
        list.Add(new PhraseEntry(words, intent));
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

    private bool IsReported(IReadOnlyList<string> tokens, int start)
    {
        for (var i = Math.Max(0, start - ReportedSpeechWindow); i < start; i++)
        {
            if (reportedSpeech.Contains(tokens[i]))
                return true;
        }

        return false;
    }

    private sealed record PhraseEntry(string[] Words, RoleRequestIntent Intent);
}
