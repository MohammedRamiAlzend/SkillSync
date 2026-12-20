using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Domain.Common;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

/// <summary>Ratings (after completion only), reports and blocks.</summary>
public sealed class TrustService(
    IRepository<ServiceRequest> requests,
    IRepository<Rating> ratings,
    IRepository<Report> reports,
    IRepository<Block> blocks,
    IRepository<User> users,
    IUnitOfWork uow,
    IClock clock,
    Mapping mapping,
    RequestService requestService,
    IRepository<AbuseFlag>? abuseFlags = null)
{
    /// <summary>Mutual five-star ratings per direction within the window that
    /// trigger an admin review flag (2026-12-20).</summary>
    public const int ReciprocalThreshold = 2;
    public const int ReciprocalWindowDays = 30;

    public async Task<Result<RatingDto>> RateAsync(
        Guid raterId, Guid requestId, CreateRatingRequest req, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<RatingDto>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        if (request.Status != RequestStatus.Completed)
            return Result<RatingDto>.Failure(ErrorCodes.InvalidState, "التقييم بعد إتمام الطلب فقط");
        if (raterId != request.RequesterId && raterId != request.ProviderId)
            return Result<RatingDto>.Failure(ErrorCodes.Forbidden, "طرفا الطلب فقط يقيّمان");
        if (req.Stars is < 1 or > 5)
            return Result<RatingDto>.Failure(ErrorCodes.Validation, "التقييم من 1 إلى 5 نجوم");
        if (ProfanityFilter.ContainsProfanity(req.Comment))
            return Result<RatingDto>.Failure(ErrorCodes.Profanity, "التعليق يحتوي ألفاظاً غير مقبولة");
        if (await ratings.AnyAsync(r => r.RequestId == requestId && r.RaterId == raterId, ct))
            return Result<RatingDto>.Failure(ErrorCodes.Conflict, "قيّمت هذا الطلب من قبل");
        var rateeId = raterId == request.RequesterId ? request.ProviderId!.Value : request.RequesterId;
        // Anti-gaming: repeated mutual five-star ratings between the same pair
        // are held hidden and flagged for admin review instead of published.
        var since = clock.UtcNow.AddDays(-ReciprocalWindowDays);
        var mineToThem = ratings.Query().Count(r => r.RaterId == raterId
            && r.RateeId == rateeId && r.Stars == 5 && r.CreatedAtUtc >= since);
        var theirsToMe = ratings.Query().Count(r => r.RaterId == rateeId
            && r.RateeId == raterId && r.Stars == 5 && r.CreatedAtUtc >= since);
        var suspicious = req.Stars == 5
            && mineToThem >= ReciprocalThreshold && theirsToMe >= ReciprocalThreshold;
        var rating = new Rating
        {
            RequestId = requestId, RaterId = raterId, RateeId = rateeId,
            Stars = req.Stars, Comment = req.Comment.Trim(), CreatedAtUtc = clock.UtcNow,
            IsHidden = suspicious,
        };
        await ratings.AddAsync(rating, ct);
        if (suspicious && abuseFlags is not null)
            await abuseFlags.AddAsync(new AbuseFlag
            {
                Kind = "reciprocal_ratings", UserAId = raterId, UserBId = rateeId,
                RelatedRatingId = rating.Id,
                Detail = $"تقييمات خمس نجوم متبادلة متكررة خلال {ReciprocalWindowDays} يوماً "
                    + $"({mineToThem + 1} مقابل {theirsToMe}) — التقييم الجديد مخفي بانتظار المراجعة",
                Status = AbuseFlagStatus.Open, CreatedAtUtc = clock.UtcNow,
            }, ct);
        await requestService.NotifyAsync(rateeId, NotificationKind.Rating,
            "وصلك تقييم جديد", $"{req.Stars} من 5 — {request.Title}", request.Id, ct);
        await uow.SaveChangesAsync(ct);
        return Result<RatingDto>.Success(new RatingDto(rating.Id, requestId, raterId,
            await mapping.NameOfAsync(raterId, ct), rateeId, rating.Stars, rating.Comment,
            rating.CreatedAtUtc));
    }

    public async Task<Result<ReportDto>> ReportAsync(Guid reporterId, CreateReportRequest req, CancellationToken ct = default)
    {
        if (req.ReportedUserId == reporterId)
            return Result<ReportDto>.Failure(ErrorCodes.Validation, "لا يمكنك الإبلاغ عن نفسك");
        if (string.IsNullOrWhiteSpace(req.Reason))
            return Result<ReportDto>.Failure(ErrorCodes.Validation, "سبب البلاغ مطلوب");
        var reported = await users.GetByIdAsync(req.ReportedUserId, ct);
        if (reported is null) return Result<ReportDto>.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        if (await reports.AnyAsync(r => r.ReporterId == reporterId
                && r.ReportedUserId == req.ReportedUserId && r.Status == ReportStatus.Open, ct))
            return Result<ReportDto>.Failure(ErrorCodes.Conflict, "لديك بلاغ مفتوح على هذا المستخدم");
        var report = new Report
        {
            ReporterId = reporterId, ReportedUserId = req.ReportedUserId,
            RelatedRequestId = req.RelatedRequestId, Reason = req.Reason.Trim(),
            Status = ReportStatus.Open, CreatedAtUtc = clock.UtcNow,
        };
        await reports.AddAsync(report, ct);
        await uow.SaveChangesAsync(ct);
        return Result<ReportDto>.Success(await ToDtoAsync(report, ct));
    }

    public async Task<Result> BlockAsync(Guid blockerId, Guid blockedId, CancellationToken ct = default)
    {
        if (blockerId == blockedId)
            return Result.Failure(ErrorCodes.Validation, "لا يمكنك حظر نفسك");
        if (await users.GetByIdAsync(blockedId, ct) is null)
            return Result.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        if (!await blocks.AnyAsync(b => b.BlockerId == blockerId && b.BlockedId == blockedId, ct))
        {
            await blocks.AddAsync(new Block { BlockerId = blockerId, BlockedId = blockedId }, ct);
            await uow.SaveChangesAsync(ct);
        }
        return Result.Success();
    }

    public async Task<Result> UnblockAsync(Guid blockerId, Guid blockedId, CancellationToken ct = default)
    {
        var block = await blocks.FirstOrDefaultAsync(
            b => b.BlockerId == blockerId && b.BlockedId == blockedId, ct);
        if (block is not null)
        {
            blocks.Remove(block);
            await uow.SaveChangesAsync(ct);
        }
        return Result.Success();
    }

    public async Task<ReportDto> ToDtoAsync(Report r, CancellationToken ct = default) => new(
        r.Id, r.ReporterId, await mapping.NameOfAsync(r.ReporterId, ct),
        r.ReportedUserId, await mapping.NameOfAsync(r.ReportedUserId, ct),
        r.RelatedRequestId, r.Reason, r.Status.ToString(), r.AdminNote, r.CreatedAtUtc);
}
