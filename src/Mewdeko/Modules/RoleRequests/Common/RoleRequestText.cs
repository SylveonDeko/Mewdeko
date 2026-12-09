using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     Pure text helpers shared by intent detection, role matching and keyword suggestions.
/// </summary>
public static partial class RoleRequestText
{
    private static readonly Dictionary<string, string[]> Contractions = new()
    {
        ["dont"] = ["do", "not"],
        ["doesnt"] = ["does", "not"],
        ["didnt"] = ["did", "not"],
        ["cant"] = ["can", "not"],
        ["cannot"] = ["can", "not"],
        ["wont"] = ["will", "not"],
        ["im"] = ["i", "am"],
        ["ive"] = ["i", "have"],
        ["youre"] = ["you", "are"],
        ["wanna"] = ["want", "to"],
        ["gimme"] = ["give", "me"]
    };

    /// <summary>
    ///     Words that never identify a role on their own.
    /// </summary>
    public static readonly IReadOnlySet<string> Stopwords = new HashSet<string>
    {
        "the", "a", "an", "and", "or", "of", "to", "i", "me", "my", "it", "in", "on", "for", "role", "roles", "is",
        "am", "you", "we", "be", "do", "not"
    };

    /// <summary>
    ///     Lowercases text, folds punctuation to spaces and drops emoji, decoration and apostrophes.
    /// </summary>
    /// <param name="text">The text to normalize.</param>
    /// <returns>The normalized text with single spaces between words.</returns>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        var cleaned = Decorations().Replace(text, " ");
        string folded;
        try
        {
            folded = cleaned.Normalize(NormalizationForm.FormKC);
        }
        catch (Exception)
        {
            folded = cleaned;
        }

        var builder = new StringBuilder(folded.Length);
        var pendingSpace = false;
        foreach (var rune in folded.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune))
            {
                if (pendingSpace && builder.Length > 0)
                    builder.Append(' ');
                pendingSpace = false;
                builder.Append(Rune.ToLowerInvariant(rune).ToString());
                continue;
            }

            switch (Rune.GetUnicodeCategory(rune))
            {
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.EnclosingMark:
                case UnicodeCategory.Format:
                    continue;
            }

            if (rune.Value is '\'' or '\u2019' or '\u2018' or '\u02BC' or '`')
                continue;

            pendingSpace = true;
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Normalizes text and splits it into words, expanding contractions such as "dont" into "do not".
    /// </summary>
    /// <param name="text">The text to split.</param>
    /// <returns>The words.</returns>
    public static string[] Tokenize(string? text)
    {
        var normalized = Normalize(text);
        if (normalized.Length == 0)
            return [];

        var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var tokens = new List<string>(words.Length + 2);
        foreach (var word in words)
        {
            if (Contractions.TryGetValue(word, out var expanded))
                tokens.AddRange(expanded);
            else
                tokens.Add(word);
        }

        return [.. tokens];
    }

    /// <summary>
    ///     Removes the parts of a message that quote someone else: block quotes, code and long quoted sentences.
    /// </summary>
    /// <param name="text">The raw message.</param>
    /// <returns>The message without quoted parts.</returns>
    public static string StripQuoted(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return "";

        try
        {
            var result = QuoteBlock().Replace(text, "");
            result = QuoteLine().Replace(result, "");
            result = Code().Replace(result, " ");
            return QuotedSpeech().Replace(result, match => CountWords(match.Value) >= 3 ? " " : match.Value);
        }
        catch (RegexMatchTimeoutException)
        {
            return text;
        }
    }

    private static int CountWords(string value)
    {
        return value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
    }

    [GeneratedRegex(@"<a?:\w+:\d+>|<[@#][!&]?\d+>|:[A-Za-z0-9_+\-]{2,32}:", RegexOptions.CultureInvariant, 50)]
    private static partial Regex Decorations();

    [GeneratedRegex(@"^[ \t]*>>>.*$", RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.CultureInvariant,
        50)]
    private static partial Regex QuoteBlock();

    [GeneratedRegex(@"^[ \t]*>.*$", RegexOptions.Multiline | RegexOptions.CultureInvariant, 50)]
    private static partial Regex QuoteLine();

    [GeneratedRegex(@"```[\s\S]*?```|`[^`\n]*`", RegexOptions.CultureInvariant, 50)]
    private static partial Regex Code();

    [GeneratedRegex("\"[^\"\\n]*\"|\u201C[^\u201D\\n]*\u201D|\u00AB[^\u00BB\\n]*\u00BB",
        RegexOptions.CultureInvariant, 50)]
    private static partial Regex QuotedSpeech();
}
