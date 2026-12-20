using System.Text;

namespace SkillSync.Application.Services;

/// <summary>
/// Arabic search normalization (2026-12-20): strips diacritics and tatweel,
/// unifies إ/أ/آ→ا, ة→ه, ى→ي, ؤ→و, ئ→ي, lowercases Latin, and collapses
/// whitespace, so «تصميم شعارات» is found by «تصميم شعار» or «تَصْمِيم».
/// The normalized form is stored in indexed SearchText columns.
/// </summary>
public static class ArabicNormalizer
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.Trim())
        {
            // Arabic diacritics (fatha..sukun, superscript alef) and tatweel.
            if (ch is >= 'ً' and <= 'ٟ' || ch == 'ٰ' || ch == 'ـ')
                continue;
            sb.Append(ch switch
            {
                'إ' or 'أ' or 'آ' or 'ٱ' => 'ا',
                'ة' => 'ه',
                'ى' => 'ي',
                'ؤ' => 'و',
                'ئ' => 'ي',
                _ => char.ToLowerInvariant(ch),
            });
        }
        return string.Join(' ', sb.ToString().Split(
            (char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Every query word must appear in the normalized haystack.</summary>
    public static bool MatchesAllWords(string normalizedHaystack, string? query)
    {
        var q = Normalize(query);
        if (q.Length == 0) return true;
        return q.Split(' ').All(word => normalizedHaystack.Contains(word));
    }
}
