using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Domain.Common;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

/// <summary>
/// Portfolio customization + CV (settled with Rami 2026-12-20): the owner
/// arranges profile sections, picks an accent from the platform palette,
/// pins up to three works, keeps experience entries, uploads a ready-made
/// PDF CV, and generates an ATS CV from profile data. Contact details stay
/// private unless the owner enables showing them.
/// </summary>
public sealed class PortfolioService(
    IRepository<User> users,
    IRepository<Skill> skills,
    IRepository<PortfolioItem> portfolio,
    IRepository<Experience> experiences,
    IUnitOfWork uow,
    ICvGenerator cvGenerator,
    ProfileService profiles)
{
    public static readonly string[] SectionKeys = ["about", "skills", "portfolio", "experience", "ratings"];
    public static readonly string[] Palette =
        ["#173f35", "#0e2c24", "#a97a24", "#7c2d12", "#1e3a5f", "#5b21b6", "#9d174d", "#334155"];
    public const long MaxCvBytes = 5 * 1024 * 1024;

    public static ProfileLayoutDto LayoutOf(User u)
    {
        var order = Split(u.SectionOrder).Where(SectionKeys.Contains).Distinct().ToList();
        var fullOrder = order.Concat(SectionKeys.Where(k => !order.Contains(k))).ToList();
        return new ProfileLayoutDto(
        fullOrder,
        Split(u.HiddenSections).Where(SectionKeys.Contains).ToList(),
        u.AccentColor, u.CoverImageUrl, u.ProfessionalTitle, u.PublicSlug);
    }

    private static List<string> Split(string csv)
        => csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public async Task<Result<ProfileLayoutDto>> UpdateLayoutAsync(
        Guid userId, UpdateProfileLayoutRequest req, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return Result<ProfileLayoutDto>.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        var order = req.SectionOrder.Where(SectionKeys.Contains).Distinct().ToList();
        if (order.Count != SectionKeys.Length)
            return Result<ProfileLayoutDto>.Failure(ErrorCodes.Validation, "ترتيب الأقسام غير صالح");
        if (!Palette.Contains(req.AccentColor))
            return Result<ProfileLayoutDto>.Failure(ErrorCodes.Validation, "اختر لوناً من لوحة ألوان المنصة");
        if (!IsSafeUrl(req.CoverImageUrl))
            return Result<ProfileLayoutDto>.Failure(ErrorCodes.Validation, "رابط صورة الغلاف يجب أن يبدأ بـ https://");
        if (ProfanityFilter.ContainsProfanity(req.ProfessionalTitle))
            return Result<ProfileLayoutDto>.Failure(ErrorCodes.Profanity, "النص يحتوي ألفاظاً غير مقبولة");
        user.SectionOrder = string.Join(',', order);
        user.HiddenSections = string.Join(',', req.HiddenSections.Where(SectionKeys.Contains).Distinct());
        user.AccentColor = req.AccentColor;
        user.CoverImageUrl = req.CoverImageUrl.Trim();
        user.ProfessionalTitle = req.ProfessionalTitle.Trim();
        user.Phone = req.Phone.Trim();
        user.ShowEmail = req.ShowEmail;
        user.ShowPhone = req.ShowPhone;
        if (string.IsNullOrWhiteSpace(user.PublicSlug)) user.PublicSlug = user.Username;
        await uow.SaveChangesAsync(ct);
        return Result<ProfileLayoutDto>.Success(LayoutOf(user));
    }

    public async Task<Result<PublicProfileDto>> GetBySlugAsync(
        Guid viewerId, string slug, CancellationToken ct = default)
    {
        var key = slug.Trim().ToLowerInvariant();
        var user = await users.FirstOrDefaultAsync(
            u => u.PublicSlug == key || u.Username == key, ct);
        if (user is null)
            return Result<PublicProfileDto>.Failure(ErrorCodes.NotFound, "الملف غير موجود");
        return await profiles.GetProfileAsync(viewerId, user.Id, ct);
    }

    // ---- Experience ----

    public async Task<Result<ExperienceDto>> AddExperienceAsync(
        Guid userId, UpsertExperienceRequest req, CancellationToken ct = default)
    {
        var invalid = ValidateExperience(req);
        if (invalid is not null) return Result<ExperienceDto>.Failure(ErrorCodes.Validation, invalid);
        var item = new Experience
        {
            UserId = userId, Title = req.Title.Trim(), Organization = req.Organization.Trim(),
            Location = req.Location.Trim(), StartYearMonth = req.StartYearMonth.Trim(),
            EndYearMonth = req.IsCurrent ? "" : req.EndYearMonth.Trim(), IsCurrent = req.IsCurrent,
            Description = req.Description.Trim(),
            SortOrder = experiences.Query().Count(e => e.UserId == userId),
        };
        await experiences.AddAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        return Result<ExperienceDto>.Success(ToDto(item));
    }

    public async Task<Result<ExperienceDto>> UpdateExperienceAsync(
        Guid userId, Guid id, UpsertExperienceRequest req, CancellationToken ct = default)
    {
        var item = await experiences.GetByIdAsync(id, ct);
        if (item is null || item.UserId != userId)
            return Result<ExperienceDto>.Failure(ErrorCodes.NotFound, "الخبرة غير موجودة");
        var invalid = ValidateExperience(req);
        if (invalid is not null) return Result<ExperienceDto>.Failure(ErrorCodes.Validation, invalid);
        item.Title = req.Title.Trim(); item.Organization = req.Organization.Trim();
        item.Location = req.Location.Trim(); item.StartYearMonth = req.StartYearMonth.Trim();
        item.EndYearMonth = req.IsCurrent ? "" : req.EndYearMonth.Trim();
        item.IsCurrent = req.IsCurrent; item.Description = req.Description.Trim();
        await uow.SaveChangesAsync(ct);
        return Result<ExperienceDto>.Success(ToDto(item));
    }

    public async Task<Result> RemoveExperienceAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var item = await experiences.GetByIdAsync(id, ct);
        if (item is null || item.UserId != userId)
            return Result.Failure(ErrorCodes.NotFound, "الخبرة غير موجودة");
        experiences.Remove(item);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ReorderExperiencesAsync(
        Guid userId, ReorderRequest req, CancellationToken ct = default)
    {
        var mine = experiences.Query().Where(e => e.UserId == userId).ToList();
        if (!SameSet(mine.Select(e => e.Id), req.OrderedIds))
            return Result.Failure(ErrorCodes.Validation, "قائمة الترتيب لا تطابق خبراتك");
        for (var i = 0; i < req.OrderedIds.Count; i++)
            mine.First(e => e.Id == req.OrderedIds[i]).SortOrder = i;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ---- Portfolio ordering / pinning ----

    public async Task<Result> ReorderPortfolioAsync(
        Guid userId, ReorderRequest req, CancellationToken ct = default)
    {
        var mine = portfolio.Query().Where(p => p.UserId == userId).ToList();
        if (!SameSet(mine.Select(p => p.Id), req.OrderedIds))
            return Result.Failure(ErrorCodes.Validation, "قائمة الترتيب لا تطابق أعمالك");
        for (var i = 0; i < req.OrderedIds.Count; i++)
            mine.First(p => p.Id == req.OrderedIds[i]).SortOrder = i;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<PortfolioItemDto>> SetPinnedAsync(
        Guid userId, Guid itemId, bool pinned, CancellationToken ct = default)
    {
        var item = await portfolio.GetByIdAsync(itemId, ct);
        if (item is null || item.UserId != userId)
            return Result<PortfolioItemDto>.Failure(ErrorCodes.NotFound, "العمل غير موجود");
        if (pinned && !item.IsPinned
            && portfolio.Query().Count(p => p.UserId == userId && p.IsPinned) >= 3)
            return Result<PortfolioItemDto>.Failure(ErrorCodes.Validation,
                "يمكنك تثبيت 3 أعمال كحد أقصى، ألغِ تثبيت عمل أولاً");
        item.IsPinned = pinned;
        await uow.SaveChangesAsync(ct);
        return Result<PortfolioItemDto>.Success(Mapping.ToPortfolioDto(item, SkillNames()));
    }

    // ---- CV ----

    public async Task<Result> UploadCvAsync(
        Guid userId, string fileName, string contentType, byte[] data, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return Result.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        if (data.Length == 0 || data.Length > MaxCvBytes)
            return Result.Failure(ErrorCodes.Validation, "حجم ملف السيرة الذاتية يجب أن يكون حتى 5 ميغابايت");
        var isPdf = contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase)
            && fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
            && data.Length > 4 && data[0] == (byte)'%' && data[1] == (byte)'P'
            && data[2] == (byte)'D' && data[3] == (byte)'F';
        if (!isPdf)
            return Result.Failure(ErrorCodes.Validation, "السيرة الذاتية يجب أن تكون ملف PDF صالحاً");
        user.CvFileName = Path.GetFileName(fileName);
        user.CvSizeBytes = data.Length;
        user.CvData = data;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> RemoveCvAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return Result.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        user.CvFileName = ""; user.CvSizeBytes = 0; user.CvData = null;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<(byte[] Data, string FileName)?> DownloadUploadedCvAsync(
        Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null || user.IsHidden || user.CvData is null || user.CvData.Length == 0)
            return null;
        return (user.CvData, string.IsNullOrWhiteSpace(user.CvFileName) ? "cv.pdf" : user.CvFileName);
    }

    public async Task<Result<(byte[] Data, string FileName, string ContentType)>> GenerateCvAsync(
        Guid userId, string format, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return Result<(byte[], string, string)>.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        var data = await BuildCvDataAsync(user, ct);
        var slug = string.IsNullOrWhiteSpace(user.PublicSlug) ? user.Username : user.PublicSlug;
        return format.ToLowerInvariant() switch
        {
            "pdf" => Result<(byte[], string, string)>.Success(
                (cvGenerator.GeneratePdf(data), $"{slug}-cv.pdf", "application/pdf")),
            "docx" => Result<(byte[], string, string)>.Success(
                (cvGenerator.GenerateDocx(data),
                 $"{slug}-cv.docx",
                 "application/vnd.openxmlformats-officedocument.wordprocessingml.document")),
            _ => Result<(byte[], string, string)>.Failure(
                ErrorCodes.Validation, "صيغة السيرة الذاتية يجب أن تكون pdf أو docx"),
        };
    }

    private async Task<CvData> BuildCvDataAsync(User user, CancellationToken ct)
    {
        var (offered, _) = await profiles.SkillsOfAsync(user.Id, ct);
        var exps = experiences.Query().Where(e => e.UserId == user.Id)
            .OrderBy(e => e.SortOrder).ToList()
            .Select(e => new CvExperience(e.Title, e.Organization, e.Location,
                e.IsCurrent ? $"{e.StartYearMonth} - Present" : $"{e.StartYearMonth} - {e.EndYearMonth}",
                e.Description)).ToList();
        var works = portfolio.Query().Where(p => p.UserId == user.Id)
            .OrderByDescending(p => p.IsPinned).ThenBy(p => p.SortOrder).ToList()
            .Select(p => new CvWork(p.Title, p.Description, p.LinkUrl)).ToList();
        var profile = await profiles.GetProfileAsync(user.Id, user.Id, ct);
        var dto = profile.Value?.User;
        return new CvData(
            user.DisplayName, user.ProfessionalTitle, user.City,
            string.IsNullOrWhiteSpace(user.PublicSlug) ? user.Username : user.PublicSlug,
            user.ShowEmail ? user.Email : null,
            user.ShowPhone && !string.IsNullOrWhiteSpace(user.Phone) ? user.Phone : null,
            user.Bio,
            offered.Select(s => $"{s.NameEn} ({s.Level})").ToList(),
            exps, works,
            dto?.AverageRating ?? 0, dto?.RatingsCount ?? 0, dto?.CompletedCount ?? 0);
    }

    private Dictionary<Guid, Skill> SkillNames() => skills.Query().ToDictionary(s => s.Id);

    private static bool SameSet(IEnumerable<Guid> mine, IReadOnlyList<Guid> ordered)
    {
        var set = mine.ToHashSet();
        return set.Count == ordered.Count && ordered.All(set.Contains)
            && ordered.Distinct().Count() == ordered.Count;
    }

    private static string? ValidateExperience(UpsertExperienceRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Organization))
            return "المسمى والجهة مطلوبان";
        if (!IsYearMonth(req.StartYearMonth))
            return "تاريخ البدء يجب أن يكون بصيغة سنة-شهر";
        if (!req.IsCurrent && !IsYearMonth(req.EndYearMonth))
            return "تاريخ الانتهاء يجب أن يكون بصيغة سنة-شهر أو حدّد أنك ما زلت تعمل هناك";
        if (!req.IsCurrent && string.CompareOrdinal(req.EndYearMonth, req.StartYearMonth) < 0)
            return "تاريخ الانتهاء قبل تاريخ البدء";
        if (ProfanityFilter.ContainsProfanity(req.Title + " " + req.Organization + " " + req.Description))
            return "النص يحتوي ألفاظاً غير مقبولة";
        return null;
    }

    private static bool IsYearMonth(string v)
        => v.Length == 7 && v[4] == '-'
           && int.TryParse(v[..4], out var y) && y is >= 1950 and <= 2100
           && int.TryParse(v[5..], out var m) && m is >= 1 and <= 12;

    private static bool IsSafeUrl(string url)
        => string.IsNullOrWhiteSpace(url) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    public static ExperienceDto ToDto(Experience e) => new(
        e.Id, e.Title, e.Organization, e.Location, e.StartYearMonth, e.EndYearMonth,
        e.IsCurrent, e.Description, e.SortOrder);
}
