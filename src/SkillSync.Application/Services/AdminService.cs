using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Domain.Common;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

/// <summary>Admin moderation: reports, suspend/hide users, hide content, logs, stats.</summary>
public sealed class AdminService(
    IRepository<User> users,
    IRepository<Skill> skills,
    IRepository<ServiceRequest> requests,
    IRepository<Offer> offers,
    IRepository<Message> messages,
    IRepository<Rating> ratings,
    IRepository<Report> reports,
    IRepository<SystemLog> systemLogs,
    IUnitOfWork uow,
    TrustService trust,
    IRepository<AbuseFlag>? abuseFlags = null,
    IClock? clock = null)
{
    public async Task<IReadOnlyList<ReportDto>> ListReportsAsync(string? status, CancellationToken ct = default)
    {
        var list = reports.Query().OrderByDescending(r => r.CreatedAtUtc).ToList();
        if (Enum.TryParse<ReportStatus>(status, true, out var parsed))
            list = list.Where(r => r.Status == parsed).ToList();
        var dtos = new List<ReportDto>();
        foreach (var r in list.Take(100)) dtos.Add(await trust.ToDtoAsync(r, ct));
        return dtos;
    }

    public async Task<Result<ReportDto>> ResolveReportAsync(Guid reportId, ResolveReportRequest req, CancellationToken ct = default)
    {
        var report = await reports.GetByIdAsync(reportId, ct);
        if (report is null) return Result<ReportDto>.Failure(ErrorCodes.NotFound, "البلاغ غير موجود");
        if (!Enum.TryParse<ReportStatus>(req.Status, true, out var status) || status == ReportStatus.Open)
            return Result<ReportDto>.Failure(ErrorCodes.Validation, "حالة البلاغ يجب أن تكون Reviewed أو Dismissed");
        report.Status = status;
        report.AdminNote = req.AdminNote.Trim();
        await uow.SaveChangesAsync(ct);
        return Result<ReportDto>.Success(await trust.ToDtoAsync(report, ct));
    }

    public IReadOnlyList<AdminUserDto> ListUsers(string? query)
    {
        var list = users.Query().OrderByDescending(u => u.CreatedAtUtc).ToList();
        if (!string.IsNullOrWhiteSpace(query))
            list = list.Where(u => u.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || u.Username.Contains(query, StringComparison.OrdinalIgnoreCase)
                || u.City.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        return list.Take(200).Select(u => new AdminUserDto(u.Id, u.Username, u.DisplayName, u.City,
            u.IsAdmin, u.IsSuspended, u.IsHidden,
            requests.Query().Count(r => r.RequesterId == u.Id || r.ProviderId == u.Id),
            reports.Query().Count(r => r.ReportedUserId == u.Id),
            u.CreatedAtUtc, u.ModerationStatus.ToString())).ToList();
    }

    public async Task<Result> SetSuspendedAsync(Guid userId, bool suspended, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return Result.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        if (user.IsAdmin) return Result.Failure(ErrorCodes.Forbidden, "لا يمكن إيقاف حساب مدير");
        user.IsSuspended = suspended;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> SetHiddenAsync(Guid userId, bool hidden, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return Result.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        if (user.IsAdmin) return Result.Failure(ErrorCodes.Forbidden, "لا يمكن إخفاء حساب مدير");
        user.IsHidden = hidden;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> HideRequestAsync(Guid requestId, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        if (!request.CanTransitionTo(RequestStatus.Hidden))
            return Result.Failure(ErrorCodes.InvalidState, "لا يمكن إخفاء طلب مغلق");
        request.Status = RequestStatus.Hidden;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> HideRatingAsync(Guid ratingId, CancellationToken ct = default)
    {
        var rating = await ratings.GetByIdAsync(ratingId, ct);
        if (rating is null) return Result.Failure(ErrorCodes.NotFound, "التقييم غير موجود");
        rating.IsHidden = true;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<SkillDto>> CreateSkillAsync(CreateSkillRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.NameAr) || string.IsNullOrWhiteSpace(req.NameEn))
            return Result<SkillDto>.Failure(ErrorCodes.Validation, "اسم المهارة بالعربي والإنجليزي مطلوب");
        if (await skills.AnyAsync(s => s.NameEn == req.NameEn.Trim(), ct))
            return Result<SkillDto>.Failure(ErrorCodes.Conflict, "المهارة موجودة من قبل");
        var skill = new Skill
        {
            NameAr = req.NameAr.Trim(), NameEn = req.NameEn.Trim(),
            Category = string.IsNullOrWhiteSpace(req.Category) ? "عام" : req.Category.Trim(),
        };
        skill.SearchText = ArabicNormalizer.Normalize(
            $"{skill.NameAr} {skill.NameEn} {skill.Category}");
        await skills.AddAsync(skill, ct);
        await uow.SaveChangesAsync(ct);
        return Result<SkillDto>.Success(new SkillDto(skill.Id, skill.NameAr, skill.NameEn, skill.Category));
    }

    public AdminStatsDto Stats() => new(
        users.Query().Count(), skills.Query().Count(s => s.IsActive),
        requests.Query().Count(r => r.Status == RequestStatus.Open),
        requests.Query().Count(r => r.Status == RequestStatus.InProgress),
        requests.Query().Count(r => r.Status == RequestStatus.Completed),
        offers.Query().Count(), messages.Query().Count(), ratings.Query().Count(),
        reports.Query().Count(r => r.Status == ReportStatus.Open),
        systemLogs.Query().Count());

    public IReadOnlyList<SystemLogDto> ListLogs(string? level, int take = 100)
    {
        var list = systemLogs.Query().OrderByDescending(l => l.TimestampUtc).ToList();
        if (!string.IsNullOrWhiteSpace(level))
            list = list.Where(l => l.Level == level).ToList();
        return list.Take(Math.Clamp(take, 1, 500)).Select(l => new SystemLogDto(
            l.Id, l.TimestampUtc, l.Level, l.Category, l.Message, l.ExceptionType,
            l.RequestMethod, l.RequestPath, l.StatusCode, l.UserId)).ToList();
    }

    // ---------- Growth/activity insights + content review (2026-12-20) ----------

    public AdminInsightsDto Insights()
    {
        var now = clock?.UtcNow ?? DateTime.UtcNow;
        var days = new List<DailyActivityDto>();
        for (var i = 13; i >= 0; i--)
        {
            var day = now.Date.AddDays(-i);
            var next = day.AddDays(1);
            days.Add(new DailyActivityDto(day.ToString("yyyy-MM-dd"),
                users.Query().Count(u => u.CreatedAtUtc >= day && u.CreatedAtUtc < next),
                requests.Query().Count(r => r.CreatedAtUtc >= day && r.CreatedAtUtc < next),
                offers.Query().Count(o => o.CreatedAtUtc >= day && o.CreatedAtUtc < next),
                messages.Query().Count(m => m.CreatedAtUtc >= day && m.CreatedAtUtc < next)));
        }
        var closed = requests.Query().Count(r =>
            r.Status == RequestStatus.Completed || r.Status == RequestStatus.Cancelled);
        var completed = requests.Query().Count(r => r.Status == RequestStatus.Completed);
        var visibleRatings = ratings.Query().Where(r => !r.IsHidden).ToList();
        var weekAgo = now.AddDays(-7);
        return new AdminInsightsDto(days,
            users.Query().Count(u => u.ModerationStatus == ModerationStatus.PendingReview),
            abuseFlags?.Query().Count(f => f.Status == AbuseFlagStatus.Open) ?? 0,
            closed == 0 ? 0 : Math.Round(100.0 * completed / closed, 1),
            visibleRatings.Count == 0 ? 0 : Math.Round(visibleRatings.Average(r => r.Stars), 2),
            users.Query().Count(u => u.CreatedAtUtc >= weekAgo),
            requests.Query().Count(r => r.CreatedAtUtc >= weekAgo),
            users.Query().Count(u => u.LastLoginAtUtc >= weekAgo));
    }

    /// <summary>Accounts waiting for content review, oldest first.</summary>
    public IReadOnlyList<AdminUserDto> ReviewQueue()
        => users.Query()
            .Where(u => u.ModerationStatus == ModerationStatus.PendingReview)
            .OrderBy(u => u.CreatedAtUtc).ToList()
            .Select(u => new AdminUserDto(u.Id, u.Username, u.DisplayName, u.City,
                u.IsAdmin, u.IsSuspended, u.IsHidden,
                requests.Query().Count(r => r.RequesterId == u.Id),
                reports.Query().Count(r => r.ReportedUserId == u.Id),
                u.CreatedAtUtc, u.ModerationStatus.ToString())).ToList();

    /// <summary>Approve publishes the account and its waiting requests;
    /// reject hides the account (content never published).</summary>
    public async Task<Result> ReviewUserAsync(Guid userId, bool approve, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null) return Result.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        if (user.IsAdmin) return Result.Failure(ErrorCodes.Forbidden, "حساب المدير لا يخضع للمراجعة");
        user.ModerationStatus = approve ? ModerationStatus.Approved : ModerationStatus.Rejected;
        if (approve)
        {
            foreach (var r in requests.Query()
                         .Where(r => r.RequesterId == userId && r.IsPendingReview).ToList())
                r.IsPendingReview = false;
        }
        else user.IsHidden = true;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<AbuseFlagDto>> ListAbuseFlagsAsync(CancellationToken ct = default)
    {
        if (abuseFlags is null) return [];
        var list = abuseFlags.Query().OrderByDescending(f => f.CreatedAtUtc).Take(100).ToList();
        var dtos = new List<AbuseFlagDto>();
        foreach (var f in list)
            dtos.Add(new AbuseFlagDto(f.Id, f.Kind, f.UserAId,
                (await users.GetByIdAsync(f.UserAId, ct))?.DisplayName ?? "—",
                f.UserBId, (await users.GetByIdAsync(f.UserBId, ct))?.DisplayName ?? "—",
                f.Detail, f.Status.ToString(), f.CreatedAtUtc));
        return dtos;
    }

    /// <summary>Dismissing a flag republishes the held rating; confirming keeps
    /// it hidden. Either way the flag leaves the open queue.</summary>
    public async Task<Result> ResolveAbuseFlagAsync(Guid flagId, string status, CancellationToken ct = default)
    {
        if (abuseFlags is null)
            return Result.Failure(ErrorCodes.NotFound, "التنبيه غير موجود");
        var flag = await abuseFlags.GetByIdAsync(flagId, ct);
        if (flag is null) return Result.Failure(ErrorCodes.NotFound, "التنبيه غير موجود");
        if (!Enum.TryParse<AbuseFlagStatus>(status, true, out var parsed)
            || parsed == AbuseFlagStatus.Open)
            return Result.Failure(ErrorCodes.Validation, "الحالة يجب أن تكون Dismissed أو Confirmed");
        flag.Status = parsed;
        if (parsed == AbuseFlagStatus.Dismissed && flag.RelatedRatingId is not null)
        {
            var rating = await ratings.GetByIdAsync(flag.RelatedRatingId.Value, ct);
            if (rating is not null) rating.IsHidden = false;
        }
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
