using System.Text.RegularExpressions;

namespace PhantomSwitch.Core;

public sealed record Suggestion(int Start, int Length, string Value, Category Category, string Reason)
{
    public string Display => $"{Category}  ·  {Value}  —  {Reason}";
}
public static class Detector
{
    private static Regex R(string pattern, RegexOptions options = RegexOptions.None) => new(pattern, options | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex Email = R(@"(?<![\w.+-])[A-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[A-Z0-9](?:[A-Z0-9-]*[A-Z0-9])?(?:\.[A-Z0-9](?:[A-Z0-9-]*[A-Z0-9])?)+(?![\w-])", RegexOptions.IgnoreCase);
    private static readonly Regex Phone = R(@"(?<![\w\d])(?:\+\d{1,3}[ .-]?)?(?:\(\d{2,4}\)|\d{2,4})[ .-]\d{3,4}[ .-]\d{3,4}(?:\s*(?:ext\.?|x)\s*\d{1,6})?(?!\w)", RegexOptions.IgnoreCase);
    private static readonly Regex Identifier = R(@"\b(?:account(?:\s+(?:number|no\.?|id))?|customer\s+id|employee\s+id|passport(?:\s+number)?|SSN|tax\s+id|routing\s+number)\s*[:#=]\s*(?<value>[A-Z0-9][A-Z0-9-]{2,39})(?![\w-])", RegexOptions.IgnoreCase);
    private static readonly Regex Person = R(@"\b(?:Dr\.|Mr\.|Mrs\.|Ms\.|Contact:|Name:)\s+(?<value>\p{Lu}[\p{L}\p{M}'’\-]+(?:\s+\p{Lu}[\p{L}\p{M}'’\-]+){1,2})");
    private static readonly Regex Org = R(@"\b(?<value>\p{Lu}[\p{L}\p{M}&'’\-]+(?:[ \t]+\p{Lu}[\p{L}\p{M}&'’\-]+){0,3}[ \t]+(?:Inc\.?|LLC|Ltd\.?|Corporation|Manufacturing|University))\b");
    public static IReadOnlyList<Suggestion> Scan(string text)
    {
        var result = new List<Suggestion>(); var reserved = Engine.ReservedSpans(text);
        void Add(Regex regex, Category category, string reason, bool capture = false, Func<string, bool>? validate = null)
        {
            foreach (Match m in regex.Matches(text))
            {
                Group g = capture ? m.Groups["value"] : m;
                if (validate != null && !validate(g.Value)) continue;
                if (reserved.Any(r => g.Index < r.Start + r.Length && g.Index + g.Length > r.Start)) continue;
                result.Add(new(g.Index, g.Length, g.Value, category, reason));
            }
        }
        Add(Email, Category.EMAIL, "email format");
        Add(Phone, Category.PHONE, "phone format; review", validate: v => v.Count(char.IsDigit) is >= 10 and <= 18 && !R(@"^\d{4}-\d{2}-\d{2}$").IsMatch(v));
        Add(Identifier, Category.IDENTIFIER, "explicit identifier label", true);
        Add(Person, Category.PERSON, "name/title cue; heuristic", true);
        Add(Org, Category.ORGANIZATION, "organization suffix; heuristic", true);
        return result.OrderBy(s => s.Start).ThenByDescending(s => s.Length).DistinctBy(s => (s.Value, s.Category)).ToArray();
    }
}
