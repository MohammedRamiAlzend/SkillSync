using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Domain.Common;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

public sealed class ProfileService(
    IRepository<User> users,
    IRepository<Skill> skills,
    IRepository<UserSkill> userSkills,
    IRepository<PortfolioItem> portfolio,
    IRepository<Experience> experiences,
    IRepository<Rating> ratings,
    IRepository<Block> blocks,
    IUnitOfWork uow,
    Mapping mapping)
{
    public async Task<IReadOnlyList<SkillDto>> ListSkillsAsync(CancellationToken ct = default)
    {
        await Task.CompletedTask;
        return skills.Query().Where(s => s.IsActive).OrderBy(s => s.Category).ThenBy(s => s.NameAr)
            .Select(s => new SkillDto(s.Id, s.NameAr, s.NameEn, s.Category)).ToList();
    }

    /// <summary>Skill suggestions while typing, Arabic-normalized (2026-12-20).</summary>
    public IReadOnlyList<SkillDto> SuggestSkills(string? query, int take = 8)
    {
        var q = ArabicNormalizer.Normalize(query);
        if (q.Length == 0) return [];
        return skills.Query().Where(s => s.IsActive).ToList()
            .Select(s => (Skill: s, Text: string.IsNullOrWhiteSpace(s.SearchText)
                ? ArabicNormalizer.Normalize($"{s.NameAr} {s.NameEn} {s.Category}")
                : s.SearchText))
            .Where(x => ArabicNormalizer.MatchesAllWords(x.Text, query))
            .OrderByDescending(x => x.Text.StartsWith(q))
            .ThenBy(x => x.Skill.NameAr.Length)
            .Take(Math.Clamp(take, 1, 20))
            .Select(x => new SkillDto(x.Skill.Id, x.Skill.NameAr, x.Skill.NameEn, x.Skill.Category))
            .ToList();
    }

    public async Task<Result<PublicProfileDto>> GetProfileAsync(Guid viewerId, Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null || (user.IsHidden && userId != viewerId))
            return Result<PublicProfileDto>.Failure(ErrorCodes.NotFound, "الملف غير موجود");
        var (offered, wanted) = await SkillsOfAsync(userId, ct);
        var skillMap = skills.Query().ToDictionary(s => s.Id);
        var items = portfolio.Query().Where(p => p.UserId == userId)
            .OrderByDescending(p => p.IsPinned).ThenBy(p => p.SortOrder)
            .ThenByDescending(p => p.CreatedAtUtc).ToList()
            .Select(p => Mapping.ToPortfolioDto(p, skillMap)).ToList();
        var exps = experiences.Query().Where(e => e.UserId == userId)
            .OrderBy(e => e.SortOrder).ThenByDescending(e => e.StartYearMonth).ToList()
            .Select(PortfolioService.ToDto).ToList();
        var userRatings = ratings.Query().Where(r => r.RateeId == userId && !r.IsHidden)
            .OrderByDescending(r => r.CreatedAtUtc).Take(20).ToList();
        var ratingDtos = new List<RatingDto>();
        foreach (var r in userRatings)
            ratingDtos.Add(new RatingDto(r.Id, r.RequestId, r.RaterId,
                await mapping.NameOfAsync(r.RaterId, ct), r.RateeId, r.Stars, r.Comment, r.CreatedAtUtc));
        var blocked = await blocks.AnyAsync(b => b.BlockerId == viewerId && b.BlockedId == userId, ct);
        return Result<PublicProfileDto>.Success(new PublicProfileDto(
            await mapping.ToUserDtoAsync(user, ct, viewerId), offered, wanted, items, ratingDtos, blocked,
            exps, PortfolioService.LayoutOf(user)));
    }

    public async Task<(List<UserSkillDto> Offered, List<UserSkillDto> Wanted)> SkillsOfAsync(
        Guid userId, CancellationToken ct = default)
    {
        await Task.CompletedTask;
        var mine = userSkills.Query().Where(us => us.UserId == userId).ToList();
        var skillMap = skills.Query().ToDictionary(s => s.Id);
        List<UserSkillDto> Map(SkillDirection d) => mine.Where(m => m.Direction == d)
            .Where(m => skillMap.ContainsKey(m.SkillId))
            .Select(m => Mapping.ToUserSkillDto(m, skillMap[m.SkillId])).ToList();
        return (Map(SkillDirection.Offered), Map(SkillDirection.Wanted));
    }

    public async Task<Result<UserDto>> UpdateProfileAsync(Guid userId, UpdateProfileRequest req, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return Result<UserDto>.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        if (string.IsNullOrWhiteSpace(req.DisplayName) || string.IsNullOrWhiteSpace(req.City))
            return Result<UserDto>.Failure(ErrorCodes.Validation, "الاسم والمدينة مطلوبان");
        if (ProfanityFilter.ContainsProfanity(req.DisplayName + " " + req.Bio))
            return Result<UserDto>.Failure(ErrorCodes.Profanity, "النص يحتوي ألفاظاً غير مقبولة");
        user.DisplayName = req.DisplayName.Trim();
        user.City = req.City.Trim();
        user.Bio = req.Bio.Trim();
        user.SearchText = ArabicNormalizer.Normalize(
            $"{user.DisplayName} {user.City} {user.ProfessionalTitle} {user.Bio} {user.Username}");
        if (!string.IsNullOrWhiteSpace(req.AvatarColor)) user.AvatarColor = req.AvatarColor.Trim();
        await uow.SaveChangesAsync(ct);
        return Result<UserDto>.Success(await mapping.ToUserDtoAsync(user, ct, user.Id));
    }

    public async Task<Result<UserSkillDto>> UpsertUserSkillAsync(Guid userId, UpsertUserSkillRequest req, CancellationToken ct = default)
    {
        if (!Enum.TryParse<SkillDirection>(req.Direction, true, out var direction)
            || !Enum.TryParse<SkillLevel>(req.Level, true, out var level))
            return Result<UserSkillDto>.Failure(ErrorCodes.Validation, "اتجاه أو مستوى المهارة غير صالح");
        var skill = await skills.GetByIdAsync(req.SkillId, ct);
        if (skill is null || !skill.IsActive)
            return Result<UserSkillDto>.Failure(ErrorCodes.NotFound, "المهارة غير موجودة");
        Currency? priceCurrency = null;
        if (req.IndicativePrice is not null)
        {
            if (direction != SkillDirection.Offered || req.IndicativePrice <= 0
                || !Enum.TryParse<Currency>(req.PriceCurrency, true, out var parsed))
                return Result<UserSkillDto>.Failure(ErrorCodes.Validation,
                    "السعر التقريبي للمهارات المعروضة فقط، ويحتاج مبلغاً موجباً وعملة (ليرة أو دولار)");
            priceCurrency = parsed;
        }
        if (ProfanityFilter.ContainsProfanity(req.Description))
            return Result<UserSkillDto>.Failure(ErrorCodes.Profanity, "النص يحتوي ألفاظاً غير مقبولة");
        var existing = await userSkills.FirstOrDefaultAsync(
            us => us.UserId == userId && us.SkillId == req.SkillId && us.Direction == direction, ct);
        if (existing is null)
        {
            existing = new UserSkill { UserId = userId, SkillId = req.SkillId, Direction = direction };
            await userSkills.AddAsync(existing, ct);
        }
        existing.Level = level;
        existing.Description = req.Description.Trim();
        existing.IndicativePrice = req.IndicativePrice;
        existing.PriceCurrency = priceCurrency;
        await uow.SaveChangesAsync(ct);
        return Result<UserSkillDto>.Success(Mapping.ToUserSkillDto(existing, skill));
    }

    public async Task<Result> RemoveUserSkillAsync(Guid userId, Guid userSkillId, CancellationToken ct = default)
    {
        var item = await userSkills.GetByIdAsync(userSkillId, ct);
        if (item is null || item.UserId != userId)
            return Result.Failure(ErrorCodes.NotFound, "المهارة غير موجودة في ملفك");
        userSkills.Remove(item);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<PortfolioItemDto>> AddPortfolioItemAsync(Guid userId, UpsertPortfolioItemRequest req, CancellationToken ct = default)
    {
        var invalid = ValidatePortfolio(userId, req, null);
        if (invalid is not null) return Result<PortfolioItemDto>.Failure(ErrorCodes.Validation, invalid);
        var item = new PortfolioItem
        {
            UserId = userId, Title = req.Title.Trim(), Description = req.Description.Trim(),
            ImageUrl = req.ImageUrl.Trim(), LinkUrl = req.LinkUrl.Trim(),
            IsPinned = req.IsPinned,
            SortOrder = portfolio.Query().Count(p => p.UserId == userId),
            RelatedSkillIds = string.Join(',', (req.RelatedSkillIds ?? []).Distinct()),
        };
        await portfolio.AddAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        return Result<PortfolioItemDto>.Success(
            Mapping.ToPortfolioDto(item, skills.Query().ToDictionary(s => s.Id)));
    }

    public async Task<Result<PortfolioItemDto>> UpdatePortfolioItemAsync(
        Guid userId, Guid itemId, UpsertPortfolioItemRequest req, CancellationToken ct = default)
    {
        var item = await portfolio.GetByIdAsync(itemId, ct);
        if (item is null || item.UserId != userId)
            return Result<PortfolioItemDto>.Failure(ErrorCodes.NotFound, "العمل غير موجود");
        var invalid = ValidatePortfolio(userId, req, item);
        if (invalid is not null) return Result<PortfolioItemDto>.Failure(ErrorCodes.Validation, invalid);
        item.Title = req.Title.Trim(); item.Description = req.Description.Trim();
        item.ImageUrl = req.ImageUrl.Trim(); item.LinkUrl = req.LinkUrl.Trim();
        item.IsPinned = req.IsPinned;
        item.RelatedSkillIds = string.Join(',', (req.RelatedSkillIds ?? []).Distinct());
        await uow.SaveChangesAsync(ct);
        return Result<PortfolioItemDto>.Success(
            Mapping.ToPortfolioDto(item, skills.Query().ToDictionary(s => s.Id)));
    }

    private string? ValidatePortfolio(Guid userId, UpsertPortfolioItemRequest req, PortfolioItem? existing)
    {
        if (string.IsNullOrWhiteSpace(req.Title)) return "عنوان العمل مطلوب";
        if (!IsSafeUrl(req.ImageUrl) || !IsSafeUrl(req.LinkUrl))
            return "الروابط يجب أن تبدأ بـ https://";
        if (ProfanityFilter.ContainsProfanity(req.Title + " " + req.Description))
            return "النص يحتوي ألفاظاً غير مقبولة";
        var related = (req.RelatedSkillIds ?? []).Distinct().ToList();
        if (related.Count > 5) return "يمكن ربط 5 مهارات كحد أقصى بالعمل";
        var known = skills.Query().Select(s => s.Id).ToHashSet();
        if (related.Any(id => !known.Contains(id))) return "مهارة مرتبطة غير موجودة";
        if (req.IsPinned && existing?.IsPinned != true
            && portfolio.Query().Count(p => p.UserId == userId && p.IsPinned) >= 3)
            return "يمكنك تثبيت 3 أعمال كحد أقصى، ألغِ تثبيت عمل أولاً";
        return null;
    }

    public async Task<Result> RemovePortfolioItemAsync(Guid userId, Guid itemId, CancellationToken ct = default)
    {
        var item = await portfolio.GetByIdAsync(itemId, ct);
        if (item is null || item.UserId != userId)
            return Result.Failure(ErrorCodes.NotFound, "العمل غير موجود");
        portfolio.Remove(item);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static bool IsSafeUrl(string url)
        => string.IsNullOrWhiteSpace(url) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}
