namespace SkillSync.Application.Services;

/// <summary>
/// Small Arabic/English profanity filter for user-visible text (messages,
/// ratings, offers, requests). Normalizes Arabic letter variants before
/// matching so simple disguises do not pass. The word list is intentionally
/// short and conservative; admin moderation remains the real safeguard.
/// </summary>
public static class ProfanityFilter
{
    private static readonly string[] Blocked =
    [
        "كس", "طيز", "شرموط", "قحبة", "منيك", "زبي", "خرا", "عير",
        "fuck", "shit", "bitch", "asshole", "bastard",
    ];

    public static bool ContainsProfanity(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var normalized = Normalize(text);
        return Blocked.Any(w => normalized.Contains(Normalize(w), StringComparison.Ordinal));
    }

    private static string Normalize(string text)
    {
        var chars = text.ToLowerInvariant()
            .Replace("إ", "ا").Replace("أ", "ا").Replace("آ", "ا")
            .Replace("ة", "ه").Replace("ى", "ي").Replace("ؤ", "و").Replace("ئ", "ي")
            .Replace("ـ", "");
        return new string(chars.Where(c => !char.IsWhiteSpace(c) && !char.IsPunctuation(c)).ToArray());
    }
}
