using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PhantomSwitch.Core;

public sealed record ReservedSpan(int Start, int Length, string Value);
public sealed record ProtectionResult(string Text, int Count, IReadOnlyList<string> Tokens, int ReservedCount)
{
    public bool CanCopy => ReservedCount == 0;
}
public sealed record RestorationResult(string Text, int Restored, int Suspicious, int Foreign, IReadOnlyList<string> Warnings);

public static class Engine
{
    public static readonly Regex ExactToken = new(@"\[\[PS_([A-F0-9]{32})_([A-Z]+)_(\d{3,})\]\]", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    // Include single brackets, changed casing, missing delimiters, and unclosed candidates.
    private static readonly Regex Reserved = new(@"\[+\s*PS[^\[\]\r\n]*\]*|\bPS_[A-Z0-9_]*\]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    public static IReadOnlyList<ReservedSpan> ReservedSpans(string text) => Reserved.Matches(text).Select(m => new ReservedSpan(m.Index, m.Length, m.Value)).ToList();
    public static ProtectionResult Protect(string text, Session session)
    {
        var reserved = ReservedSpans(text);
        var aliases = session.Entities.Where(e => e.Enabled).SelectMany(e => e.Aliases.Select(a => (Entity: e, Alias: a)))
            .OrderByDescending(x => x.Alias.Value.Length).ThenBy(x => x.Entity.Token, StringComparer.Ordinal)
            .GroupBy(x => x.Alias.Value[0]).ToDictionary(g => g.Key, g => g.ToArray());
        var output = new StringBuilder(); var used = new List<string>(); int i = 0, r = 0;
        while (i < text.Length)
        {
            if (r < reserved.Count && i == reserved[r].Start) { output.Append(reserved[r].Value); i += reserved[r++].Length; continue; }
            int limit = r < reserved.Count ? reserved[r].Start : text.Length;
            if (!aliases.TryGetValue(text[i], out var candidates)) { output.Append(text[i++]); continue; }
            var match = candidates.FirstOrDefault(x => i + x.Alias.Value.Length <= limit && text.AsSpan(i).StartsWith(x.Alias.Value, StringComparison.Ordinal) &&
                (x.Alias.Mode == MatchMode.ExactSubstring || Boundary(text, i, x.Alias.Value.Length)));
            if (match.Entity != null) { output.Append(match.Entity.Token); used.Add(match.Entity.Token); i += match.Alias.Value.Length; }
            else output.Append(text[i++]);
        }
        return new(output.ToString(), used.Count, used.Distinct().ToArray(), reserved.Count);
    }
    public static bool Boundary(string text, int start, int length) =>
        !(IsWord(text, start) && start > 0 && IsWord(text, Previous(text, start))) &&
        !(IsWord(text, Previous(text, start + length)) && start + length < text.Length && IsWord(text, start + length));
    private static int Previous(string s, int i) => i > 1 && char.IsLowSurrogate(s[i - 1]) && char.IsHighSurrogate(s[i - 2]) ? i - 2 : i - 1;
    private static bool IsWord(string s, int index)
    {
        if (index < 0 || index >= s.Length) return false;
        var c = CharUnicodeInfo.GetUnicodeCategory(s, index);
        return c is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.ConnectorPunctuation;
    }
    public static RestorationResult Restore(string text, Session session)
    {
        var map = session.Entities.ToDictionary(e => e.Token, e => e.Canonical, StringComparer.Ordinal);
        var result = new StringBuilder(); int cursor = 0, restored = 0, suspicious = 0, foreign = 0;
        foreach (var span in ReservedSpans(text))
        {
            result.Append(text.AsSpan(cursor, span.Start - cursor));
            if (map.TryGetValue(span.Value, out var canonical)) { result.Append(canonical); restored++; }
            else
            {
                result.Append(span.Value); suspicious++;
                var m = ExactToken.Match(span.Value);
                if (m.Success && m.Value == span.Value && m.Groups[1].Value != session.Namespace) foreign++;
            }
            cursor = span.Start + span.Length;
        }
        result.Append(text.AsSpan(cursor));
        var warnings = new List<string>();
        if (foreign > 0) warnings.Add($"{foreign} placeholder(s) belong to another session. Select the session used to protect the prompt.");
        if (suspicious > foreign) warnings.Add($"{suspicious - foreign} unknown or apparently modified placeholder(s) were left unchanged. Check them manually; identities are never guessed.");
        return new(result.ToString(), restored, suspicious, foreign, warnings);
    }
}
