using System.Text.RegularExpressions;

namespace Mewdeko.Modules.RoleRequests.Common;

/// <summary>
///     Proposes extra keywords for a role from its name. The proposals are only suggestions and nothing is stored
///     until an admin accepts them.
/// </summary>
public static partial class RoleKeywordSuggester
{
    /// <summary>
    ///     The most suggestions returned for one role.
    /// </summary>
    public const int MaxSuggestions = 12;

    private const int MaxLength = 40;

    private static readonly HashSet<string> Colours =
    [
        "red", "orange", "yellow", "green", "blue", "purple", "pink", "black", "white", "gray", "grey", "brown",
        "cyan", "teal", "magenta", "violet", "indigo", "lime", "gold", "silver", "maroon", "navy", "crimson",
        "turquoise", "lavender", "peach", "mint", "coral"
    ];

    private static readonly HashSet<string> PingWords =
    [
        "ping", "pings", "notif", "notifs", "notification", "notifications", "alert", "alerts", "announcement",
        "announcements"
    ];

    private static readonly HashSet<string> PronounWords =
    [
        "he", "him", "his", "she", "her", "hers", "they", "them", "their", "theirs", "it", "its", "xe", "xem", "xyr",
        "ze", "zir", "zem", "hir", "fae", "faer", "ey", "em", "eir", "any", "ask", "pronoun", "pronouns"
    ];

    private static readonly HashSet<string> GenericWords =
    [
        "role", "roles", "team", "club", "group", "squad", "member", "members", "the", "and", "for", "with", "ping",
        "pings", "notif", "notifs", "notification", "notifications", "alert", "alerts"
    ];

    private static readonly string[][] Regions =
    [
        ["europe", "eu", "european"],
        ["north america", "na", "north american"],
        ["south america", "latam", "south american"],
        ["asia", "asian"],
        ["oceania", "oce", "oceanic"],
        ["africa", "african"],
        ["middle east", "mena"],
        ["uk", "united kingdom", "britain", "british"],
        ["australia", "aus", "aussie", "australian"]
    ];

    private static readonly string[][] Platforms =
    [
        ["pc", "computer", "desktop"],
        ["playstation", "ps", "ps4", "ps5", "psn"],
        ["xbox", "xbox one", "xbox series", "xsx"],
        ["switch", "nintendo", "nintendo switch"],
        ["mobile", "phone", "smartphone"],
        ["ios", "iphone", "apple"],
        ["android"]
    ];

    /// <summary>
    ///     Proposes keywords for a role name: the name without emoji and decoration, its meaningful words, and
    ///     patterns for colours, pronouns, ping roles, regions, platforms and plural or singular forms.
    /// </summary>
    /// <param name="roleName">The role name.</param>
    /// <returns>Lowercase keyword proposals, best first, without duplicates.</returns>
    public static IReadOnlyList<string> Suggest(string? roleName)
    {
        var tokens = RoleRequestText.Tokenize(roleName).ToList();
        while (tokens.Count > 1 && tokens[^1] is "role" or "roles")
            tokens.RemoveAt(tokens.Count - 1);

        if (tokens.Count == 0 || tokens.All(RoleRequestText.Stopwords.Contains))
            return [];

        var results = new Suggestions();
        var phrase = string.Join(' ', tokens);
        results.Add(phrase);

        var isPronoun = IsPronounRole(roleName, tokens);
        if (isPronoun)
        {
            if (!tokens.Any(x => x.StartsWith("pronoun", StringComparison.Ordinal)))
            {
                results.Add($"{phrase} pronouns");
                results.Add($"pronouns {phrase}");
            }

            return results.Take();
        }

        AddPingForms(results, tokens);
        AddColourForms(results, tokens, phrase);
        AddGroupForms(results, Regions, phrase, "region");
        AddGroupForms(results, Platforms, phrase, "players");
        results.Add(Alternate(phrase));

        if (tokens.Count > 1)
        {
            foreach (var word in tokens.Where(IsMeaningful))
                results.Add(word);
        }

        foreach (var word in tokens.Where(IsMeaningful))
            results.Add(Alternate(word));

        return results.Take();
    }

    /// <summary>
    ///     Gives the plural of a word that is singular and the singular of a word that is plural.
    /// </summary>
    /// <param name="text">A word or a phrase, of which the last word is changed.</param>
    /// <returns>The other form, or an empty string when there is no sensible one.</returns>
    public static string Alternate(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        var split = text.LastIndexOf(' ');
        var head = split < 0 ? "" : text[..(split + 1)];
        var word = split < 0 ? text : text[(split + 1)..];
        if (word.Length < 3 || char.IsDigit(word[^1]))
            return "";

        string other;
        if (word.EndsWith("ies", StringComparison.Ordinal) && word.Length > 4)
            other = word[..^3] + "y";
        else if (word.EndsWith("ves", StringComparison.Ordinal) && word.Length > 4)
            other = word[..^3] + "f";
        else if (word.EndsWith("ses", StringComparison.Ordinal) || word.EndsWith("xes", StringComparison.Ordinal) ||
                 word.EndsWith("zes", StringComparison.Ordinal) || word.EndsWith("ches", StringComparison.Ordinal) ||
                 word.EndsWith("shes", StringComparison.Ordinal))
            other = word[..^2];
        else if (word.EndsWith('s') && !word.EndsWith("ss", StringComparison.Ordinal) &&
                 !word.EndsWith("us", StringComparison.Ordinal) && !word.EndsWith("is", StringComparison.Ordinal) &&
                 word.Length > 3)
            other = word[..^1];
        else if (word.EndsWith('y') && word.Length > 3 && !"aeiou".Contains(word[^2]))
            other = word[..^1] + "ies";
        else if (word.EndsWith('s') || word.EndsWith('x') || word.EndsWith('z') ||
                 word.EndsWith("ch", StringComparison.Ordinal) || word.EndsWith("sh", StringComparison.Ordinal))
            other = word + "es";
        else
            other = word + "s";

        return head + other;
    }

    private static bool IsPronounRole(string? roleName, List<string> tokens)
    {
        if (string.IsNullOrWhiteSpace(roleName) || tokens.Count is < 2 or > 3)
            return false;

        return tokens.All(PronounWords.Contains) && (PronounSlash().IsMatch(roleName) || tokens.Count == 2);
    }

    private static bool IsMeaningful(string word)
    {
        return word.Length >= 3 && !GenericWords.Contains(word) && !RoleRequestText.Stopwords.Contains(word);
    }

    private static void AddPingForms(Suggestions results, List<string> tokens)
    {
        if (!tokens.Any(PingWords.Contains))
            return;

        var baseWords = tokens.Where(x => !PingWords.Contains(x) && !RoleRequestText.Stopwords.Contains(x)).ToList();
        if (baseWords.Count == 0)
            return;

        var text = string.Join(' ', baseWords);
        results.Add($"{text} pings");
        results.Add($"{text} notifications");
        results.Add($"{text} notifs");
        results.Add($"{text} ping");
    }

    private static void AddColourForms(Suggestions results, List<string> tokens, string phrase)
    {
        var colour = tokens.FirstOrDefault(Colours.Contains);
        if (colour is null)
            return;

        var target = Colours.Contains(tokens[^1]) ? phrase : colour;
        results.Add($"{target} color");
        results.Add($"{target} colour");

        var swapped = colour switch
        {
            "gray" => "grey",
            "grey" => "gray",
            _ => null
        };
        if (swapped is null)
            return;

        var swappedTarget = target.Replace(colour, swapped, StringComparison.Ordinal);
        results.Add($"{swappedTarget} color");
        results.Add($"{swappedTarget} colour");
    }

    private static void AddGroupForms(Suggestions results, string[][] groups, string phrase, string suffix)
    {
        var padded = $" {phrase} ";
        foreach (var group in groups)
        {
            var hit = group.FirstOrDefault(alias => padded.Contains($" {alias} ", StringComparison.Ordinal));
            if (hit is null)
                continue;

            foreach (var alias in group.Where(x => x != hit))
                results.Add(alias);
            results.Add($"{group[0]} {suffix}");
        }
    }

    [GeneratedRegex(@"\b[A-Za-z]{2,5}\s*/\s*[A-Za-z]{2,5}", RegexOptions.CultureInvariant, 50)]
    private static partial Regex PronounSlash();

    private sealed class Suggestions
    {
        private readonly List<string> items = [];
        private readonly HashSet<string> seen = [];

        public void Add(string value)
        {
            value = value.Trim();
            if (value.Length == 0 || value.Length > MaxLength || !seen.Add(value))
                return;
            items.Add(value);
        }

        public IReadOnlyList<string> Take()
        {
            return items.Take(MaxSuggestions).ToList();
        }
    }
}
