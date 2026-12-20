using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Domain.Common;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

/// <summary>
/// Service requests and offers. Lifecycle:
/// Open → (offer accepted) InProgress → Completed | Cancelled.
/// Messaging unlocks only after acceptance. Ratings only after completion.
/// </summary>
public sealed class RequestService(
    IRepository<User> users,
    IRepository<Skill> skills,
    IRepository<ServiceRequest> requests,
    IRepository<Offer> offers,
    IRepository<Message> messages,
    IRepository<Notification> notifications,
    IRepository<Rating> ratings,
    IRepository<Block> blocks,
    IRepository<UserSkill> userSkills,
    IUnitOfWork uow,
    IClock clock,
    Mapping mapping,
    IRepository<MessageAttachment>? attachments = null,
    IRealtimeNotifier? realtime = null,
    IExternalEmailNotifier? email = null)
{
    // Anti-abuse rate limits (2026-12-20): clear Arabic rejection, stable code.
    public const int MaxRequestsPerDay = 10;
    public const int MaxOffersPerDay = 30;
    public const int MaxMessagesPerHour = 100;
    public const long MaxAttachmentBytes = 5 * 1024 * 1024;

    public async Task<Result<RequestDto>> CreateAsync(Guid requesterId, CreateRequestRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Description))
            return Result<RequestDto>.Failure(ErrorCodes.Validation, "عنوان الطلب ووصفه مطلوبان");
        if (!Enum.TryParse<CompensationType>(req.CompensationType, true, out var compensation))
            return Result<RequestDto>.Failure(ErrorCodes.Validation, "نوع المقابل غير صالح");
        Currency? budgetCurrency = null;
        if (compensation == CompensationType.Money)
        {
            if (req.BudgetAmount is null or <= 0
                || !Enum.TryParse<Currency>(req.BudgetCurrency, true, out var parsedBudget))
                return Result<RequestDto>.Failure(ErrorCodes.Validation,
                    "الطلب بمقابل مادي يحتاج ميزانية موجبة وعملة (ليرة أو دولار)");
            budgetCurrency = parsedBudget;
        }
        else if (req.BudgetAmount is not null)
        {
            if (req.BudgetAmount <= 0
                || !Enum.TryParse<Currency>(req.BudgetCurrency, true, out var parsedBudget))
                return Result<RequestDto>.Failure(ErrorCodes.Validation, "الميزانية تحتاج مبلغاً موجباً وعملة");
            budgetCurrency = parsedBudget;
        }
        if (compensation != CompensationType.Money && string.IsNullOrWhiteSpace(req.ExchangeOffer))
            return Result<RequestDto>.Failure(ErrorCodes.Validation, "اكتب ما تعرضه بالمقابل");
        if (req.OfferDeadlineUtc is not null
            && (req.OfferDeadlineUtc <= clock.UtcNow
                || req.OfferDeadlineUtc > clock.UtcNow.AddDays(90)))
            return Result<RequestDto>.Failure(ErrorCodes.Validation,
                "مهلة تقديم العروض يجب أن تكون في المستقبل وبحد أقصى 90 يوماً");
        if (ProfanityFilter.ContainsProfanity(req.Title + " " + req.Description + " " + req.ExchangeOffer))
            return Result<RequestDto>.Failure(ErrorCodes.Profanity, "النص يحتوي ألفاظاً غير مقبولة");
        var requester = await users.GetByIdAsync(requesterId, ct);
        if (requester is null)
            return Result<RequestDto>.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
        if (requests.Query().Count(r => r.RequesterId == requesterId
                && r.CreatedAtUtc >= clock.UtcNow.AddDays(-1)) >= MaxRequestsPerDay)
            return Result<RequestDto>.Failure(ErrorCodes.RateLimited,
                $"وصلت لحد الطلبات اليومي ({MaxRequestsPerDay} طلبات) — حاول غداً");
        var skill = await skills.GetByIdAsync(req.SkillId, ct);
        if (skill is null || !skill.IsActive)
            return Result<RequestDto>.Failure(ErrorCodes.NotFound, "المهارة غير موجودة");
        if (req.TargetProviderId is not null)
        {
            if (req.TargetProviderId == requesterId)
                return Result<RequestDto>.Failure(ErrorCodes.Validation, "لا يمكنك طلب خدمة من نفسك");
            var target = await users.GetByIdAsync(req.TargetProviderId.Value, ct);
            if (target is null || target.IsHidden || target.IsSuspended)
                return Result<RequestDto>.Failure(ErrorCodes.NotFound, "المقدّم غير موجود");
            if (await IsBlockedEitherWayAsync(requesterId, target.Id, ct))
                return Result<RequestDto>.Failure(ErrorCodes.Blocked, "لا يمكن التواصل مع هذا المستخدم");
        }
        var request = new ServiceRequest
        {
            RequesterId = requesterId,
            TargetProviderId = req.TargetProviderId,
            SkillId = req.SkillId,
            Title = req.Title.Trim(),
            Description = req.Description.Trim(),
            ExchangeOffer = req.ExchangeOffer.Trim(),
            CompensationType = compensation,
            BudgetAmount = req.BudgetAmount,
            BudgetCurrency = budgetCurrency,
            City = req.City.Trim(),
            OfferDeadlineUtc = req.OfferDeadlineUtc,
            Status = RequestStatus.Open,
            // Unreviewed accounts' requests wait for admin approval (2026-12-20).
            IsPendingReview = requester.ModerationStatus != ModerationStatus.Approved,
            CreatedAtUtc = clock.UtcNow,
        };
        await requests.AddAsync(request, ct);
        if (request.IsPendingReview)
        {
            // Not published yet: no tender/target notifications until approved.
            await uow.SaveChangesAsync(ct);
            return Result<RequestDto>.Success(await ToDtoAsync(request, ct));
        }
        if (req.TargetProviderId is not null)
            await NotifyAsync(req.TargetProviderId.Value, NotificationKind.System,
                "طلب خدمة جديد موجّه إليك", request.Title, request.Id, ct);
        else
        {
            // Tender published: notify providers who offer this skill (2026-12-20).
            var providerIds = userSkills.Query()
                .Where(us => us.SkillId == req.SkillId
                    && us.Direction == SkillDirection.Offered
                    && us.UserId != requesterId)
                .Select(us => us.UserId).Distinct().Take(100).ToList();
            foreach (var providerId in providerIds)
            {
                var provider = await users.GetByIdAsync(providerId, ct);
                if (provider is null || provider.IsHidden || provider.IsSuspended) continue;
                if (await IsBlockedEitherWayAsync(requesterId, providerId, ct)) continue;
                await NotifyAsync(providerId, NotificationKind.TenderPublished,
                    "طلب جديد بمهارتك — قدّم عرضك", request.Title, request.Id, ct);
            }
        }
        await uow.SaveChangesAsync(ct);
        return Result<RequestDto>.Success(await ToDtoAsync(request, ct));
    }

    public async Task<IReadOnlyList<RequestDto>> ListOpenAsync(
        Guid viewerId, Guid? skillId, string? city, CancellationToken ct = default)
    {
        var blockedIds = blocks.Query().Where(b => b.BlockerId == viewerId)
            .Select(b => b.BlockedId).ToHashSet();
        var list = requests.Query()
            .Where(r => r.Status == RequestStatus.Open && !r.IsPendingReview && r.RequesterId != viewerId
                && (r.TargetProviderId == null || r.TargetProviderId == viewerId))
            .OrderByDescending(r => r.CreatedAtUtc).ToList()
            .Where(r => !blockedIds.Contains(r.RequesterId));
        if (skillId is not null) list = list.Where(r => r.SkillId == skillId);
        if (!string.IsNullOrWhiteSpace(city))
            list = list.Where(r => r.City.Contains(city.Trim(), StringComparison.OrdinalIgnoreCase));
        var dtos = new List<RequestDto>();
        foreach (var r in list.Take(100)) dtos.Add(await ToDtoAsync(r, ct));
        return dtos;
    }

    public async Task<IReadOnlyList<RequestDto>> ListMineAsync(Guid userId, CancellationToken ct = default)
    {
        var list = requests.Query()
            .Where(r => r.RequesterId == userId || r.ProviderId == userId
                || r.TargetProviderId == userId)
            .OrderByDescending(r => r.CreatedAtUtc).ToList();
        // Also include requests where I made an offer.
        var offeredIds = offers.Query().Where(o => o.ProviderId == userId)
            .Select(o => o.RequestId).ToHashSet();
        var extra = requests.Query().Where(r => offeredIds.Contains(r.Id)).ToList()
            .Where(r => list.All(x => x.Id != r.Id));
        var dtos = new List<RequestDto>();
        foreach (var r in list.Concat(extra).OrderByDescending(r => r.CreatedAtUtc))
            dtos.Add(await ToDtoAsync(r, ct));
        return dtos;
    }

    public async Task<Result<RequestDetailDto>> GetDetailAsync(Guid viewerId, Guid requestId, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null || request.Status == RequestStatus.Hidden)
            return Result<RequestDetailDto>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        if (request.IsPendingReview && viewerId != request.RequesterId)
            return Result<RequestDetailDto>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        var isParty = viewerId == request.RequesterId || viewerId == request.ProviderId;
        var myOffer = await offers.FirstOrDefaultAsync(
            o => o.RequestId == requestId && o.ProviderId == viewerId, ct);
        if (!isParty && myOffer is null && request.Status != RequestStatus.Open)
            return Result<RequestDetailDto>.Failure(ErrorCodes.Forbidden, "لا يمكنك عرض هذا الطلب");

        // Award criteria order for the requester: accepted first, then price,
        // then provider rating, then promised delivery time (2026-12-20).
        var requestOffers = offers.Query().Where(o => o.RequestId == requestId).ToList();
        // Only the requester sees all offers; a provider sees only their own.
        var visible = viewerId == request.RequesterId
            ? requestOffers
            : requestOffers.Where(o => o.ProviderId == viewerId).ToList();
        var offerDtos = new List<OfferDto>();
        foreach (var o in visible) offerDtos.Add(await ToOfferDtoAsync(o, ct));
        offerDtos = offerDtos
            .OrderBy(o => o.Status == nameof(OfferStatus.Accepted) ? 0 : 1)
            .ThenBy(o => o.PriceAmount ?? decimal.MaxValue)
            .ThenByDescending(o => o.ProviderRating)
            .ThenBy(o => o.DeliveryDays)
            .ThenByDescending(o => o.CreatedAtUtc).ToList();

        var canMessage = isParty && request.Status is RequestStatus.InProgress or RequestStatus.Completed;
        var hasRated = await ratings.AnyAsync(r => r.RequestId == requestId && r.RaterId == viewerId, ct);
        var canRate = isParty && request.Status == RequestStatus.Completed && !hasRated;
        return Result<RequestDetailDto>.Success(new RequestDetailDto(
            await ToDtoAsync(request, ct), offerDtos, canMessage, canRate, hasRated));
    }

    public async Task<Result<OfferDto>> CreateOfferAsync(
        Guid providerId, Guid requestId, CreateOfferRequest req, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<OfferDto>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        if (request.Status != RequestStatus.Open)
            return Result<OfferDto>.Failure(ErrorCodes.InvalidState, "الطلب لم يعد مفتوحاً للعروض");
        if (request.OfferDeadlineUtc is not null && clock.UtcNow >= request.OfferDeadlineUtc)
            return Result<OfferDto>.Failure(ErrorCodes.InvalidState,
                "انتهت مهلة تقديم العروض على هذا الطلب");
        if (req.DeliveryDays is < 1 or > 365)
            return Result<OfferDto>.Failure(ErrorCodes.Validation,
                "مدة التنفيذ يجب أن تكون بين يوم و365 يوماً");
        if ((req.Terms?.Length ?? 0) > 1000)
            return Result<OfferDto>.Failure(ErrorCodes.Validation, "شروط العرض طويلة جداً");
        if (request.IsPendingReview)
            return Result<OfferDto>.Failure(ErrorCodes.PendingReview,
                "هذا الطلب بانتظار مراجعة الإدارة ولم يُنشر بعد");
        var provider = await users.GetByIdAsync(providerId, ct);
        if (provider is null || provider.ModerationStatus != ModerationStatus.Approved)
            return Result<OfferDto>.Failure(ErrorCodes.PendingReview,
                "حسابك قيد مراجعة الإدارة — يمكنك تقديم العروض بعد اعتماد الحساب");
        if (offers.Query().Count(o => o.ProviderId == providerId
                && o.CreatedAtUtc >= clock.UtcNow.AddDays(-1)) >= MaxOffersPerDay)
            return Result<OfferDto>.Failure(ErrorCodes.RateLimited,
                $"وصلت لحد العروض اليومي ({MaxOffersPerDay} عرضاً) — حاول غداً");
        if (request.RequesterId == providerId)
            return Result<OfferDto>.Failure(ErrorCodes.Validation, "لا يمكنك تقديم عرض على طلبك");
        if (request.TargetProviderId is not null && request.TargetProviderId != providerId)
            return Result<OfferDto>.Failure(ErrorCodes.Forbidden, "هذا الطلب موجّه لمقدّم آخر");
        if (await IsBlockedEitherWayAsync(providerId, request.RequesterId, ct))
            return Result<OfferDto>.Failure(ErrorCodes.Blocked, "لا يمكن التواصل مع هذا المستخدم");
        if (!Enum.TryParse<CompensationType>(req.CompensationType, true, out var offerCompensation)
            || offerCompensation == CompensationType.Either)
            return Result<OfferDto>.Failure(ErrorCodes.Validation, "نوع مقابل العرض غير صالح");
        if (request.CompensationType == CompensationType.Exchange && offerCompensation != CompensationType.Exchange)
            return Result<OfferDto>.Failure(ErrorCodes.Validation, "هذا الطلب بمقابل تبادل مهارة فقط");
        if (request.CompensationType == CompensationType.Money && offerCompensation != CompensationType.Money)
            return Result<OfferDto>.Failure(ErrorCodes.Validation, "هذا الطلب بمقابل مادي فقط، حدّد سعرك");
        Currency? priceCurrency = null;
        if (offerCompensation == CompensationType.Money)
        {
            if (req.PriceAmount is null or <= 0
                || !Enum.TryParse<Currency>(req.PriceCurrency, true, out var parsedPrice))
                return Result<OfferDto>.Failure(ErrorCodes.Validation,
                    "العرض المادي يحتاج سعراً موجباً وعملة (ليرة أو دولار)");
            priceCurrency = parsedPrice;
        }
        else if (string.IsNullOrWhiteSpace(req.ExchangeTerms))
            return Result<OfferDto>.Failure(ErrorCodes.Validation, "اكتب شروط التبادل في عرضك");
        if (string.IsNullOrWhiteSpace(req.Message))
            return Result<OfferDto>.Failure(ErrorCodes.Validation, "رسالة العرض مطلوبة");
        if (ProfanityFilter.ContainsProfanity(req.Message + " " + req.ExchangeTerms + " " + req.Terms))
            return Result<OfferDto>.Failure(ErrorCodes.Profanity, "النص يحتوي ألفاظاً غير مقبولة");
        if (await offers.AnyAsync(o => o.RequestId == requestId && o.ProviderId == providerId
                && o.Status == OfferStatus.Pending, ct))
            return Result<OfferDto>.Failure(ErrorCodes.Conflict, "لديك عرض قائم على هذا الطلب");

        var offer = new Offer
        {
            RequestId = requestId, ProviderId = providerId,
            Message = req.Message.Trim(), ExchangeTerms = req.ExchangeTerms.Trim(),
            CompensationType = offerCompensation,
            PriceAmount = offerCompensation == CompensationType.Money ? req.PriceAmount : null,
            PriceCurrency = priceCurrency,
            DeliveryDays = req.DeliveryDays, Terms = (req.Terms ?? "").Trim(),
            Status = OfferStatus.Pending, CreatedAtUtc = clock.UtcNow,
        };
        await offers.AddAsync(offer, ct);
        await NotifyAsync(request.RequesterId, NotificationKind.OfferReceived,
            "عرض جديد على طلبك", request.Title, request.Id, ct);
        await uow.SaveChangesAsync(ct);
        await EmailAlertAsync(request.RequesterId, "SkillSync — عرض جديد على طلبك",
            $"وصلك عرض جديد على طلبك «{request.Title}». افتح المنصة لمقارنته مع بقية العروض.", ct);
        return Result<OfferDto>.Success(await ToOfferDtoAsync(offer, ct));
    }

    public async Task<Result<RequestDto>> AcceptOfferAsync(Guid requesterId, Guid requestId, Guid offerId, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<RequestDto>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        if (request.RequesterId != requesterId)
            return Result<RequestDto>.Failure(ErrorCodes.Forbidden, "صاحب الطلب فقط يقبل العروض");
        if (!request.CanTransitionTo(RequestStatus.InProgress))
            return Result<RequestDto>.Failure(ErrorCodes.InvalidState, "حالة الطلب لا تسمح بقبول عرض");
        var offer = await offers.GetByIdAsync(offerId, ct);
        if (offer is null || offer.RequestId != requestId || offer.Status != OfferStatus.Pending)
            return Result<RequestDto>.Failure(ErrorCodes.NotFound, "العرض غير موجود أو لم يعد قائماً");

        offer.Status = OfferStatus.Accepted;
        request.Status = RequestStatus.InProgress;
        request.AcceptedOfferId = offer.Id;
        request.ProviderId = offer.ProviderId;
        request.AgreedAmount = offer.PriceAmount;
        request.AgreedCurrency = offer.PriceCurrency;
        request.AgreedExchangeTerms = offer.ExchangeTerms;
        var others = offers.Query().Where(o => o.RequestId == requestId
            && o.Id != offer.Id && o.Status == OfferStatus.Pending).ToList();
        foreach (var other in others)
        {
            other.Status = OfferStatus.Rejected;
            await NotifyAsync(other.ProviderId, NotificationKind.OfferRejected,
                "تم اختيار عرض آخر", request.Title, request.Id, ct);
        }
        await NotifyAsync(offer.ProviderId, NotificationKind.OfferAccepted,
            "تم قبول عرضك — يمكنكما التراسل الآن", request.Title, request.Id, ct);
        await uow.SaveChangesAsync(ct);
        return Result<RequestDto>.Success(await ToDtoAsync(request, ct));
    }

    public async Task<Result> RejectOfferAsync(Guid requesterId, Guid requestId, Guid offerId, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null || request.RequesterId != requesterId)
            return Result.Failure(ErrorCodes.Forbidden, "صاحب الطلب فقط يرفض العروض");
        var offer = await offers.GetByIdAsync(offerId, ct);
        if (offer is null || offer.RequestId != requestId || offer.Status != OfferStatus.Pending)
            return Result.Failure(ErrorCodes.NotFound, "العرض غير موجود أو لم يعد قائماً");
        offer.Status = OfferStatus.Rejected;
        await NotifyAsync(offer.ProviderId, NotificationKind.OfferRejected,
            "تم رفض عرضك", request.Title, request.Id, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> WithdrawOfferAsync(Guid providerId, Guid offerId, CancellationToken ct = default)
    {
        var offer = await offers.GetByIdAsync(offerId, ct);
        if (offer is null || offer.ProviderId != providerId)
            return Result.Failure(ErrorCodes.NotFound, "العرض غير موجود");
        if (offer.Status != OfferStatus.Pending)
            return Result.Failure(ErrorCodes.InvalidState, "لا يمكن سحب عرض لم يعد قائماً");
        offer.Status = OfferStatus.Withdrawn;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<RequestDto>> CompleteAsync(Guid userId, Guid requestId, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<RequestDto>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        if (userId != request.RequesterId && userId != request.ProviderId)
            return Result<RequestDto>.Failure(ErrorCodes.Forbidden, "طرفا الطلب فقط ينهيانه");
        if (request.Status != RequestStatus.InProgress)
            return Result<RequestDto>.Failure(ErrorCodes.InvalidState, "الطلب ليس قيد التنفيذ");
        // Both parties confirm receipt: the requester confirms the service,
        // the provider confirms the agreed compensation (money paid outside
        // the platform, or the exchange delivered). Completion needs both.
        if (userId == request.RequesterId)
        {
            if (request.RequesterConfirmedAtUtc is not null)
                return Result<RequestDto>.Failure(ErrorCodes.Conflict, "أكّدت الاستلام من قبل، بانتظار تأكيد الطرف الآخر");
            request.RequesterConfirmedAtUtc = clock.UtcNow;
        }
        else
        {
            if (request.ProviderConfirmedAtUtc is not null)
                return Result<RequestDto>.Failure(ErrorCodes.Conflict, "أكّدت الاستلام من قبل، بانتظار تأكيد الطرف الآخر");
            request.ProviderConfirmedAtUtc = clock.UtcNow;
        }
        var other = userId == request.RequesterId ? request.ProviderId : request.RequesterId;
        if (request.RequesterConfirmedAtUtc is not null && request.ProviderConfirmedAtUtc is not null)
        {
            request.Status = RequestStatus.Completed;
            request.CompletedAtUtc = clock.UtcNow;
            if (other is not null)
                await NotifyAsync(other.Value, NotificationKind.Completed,
                    "اكتمل الطلب بتأكيد الطرفين — يمكنك التقييم الآن", request.Title, request.Id, ct);
        }
        else if (other is not null)
            await NotifyAsync(other.Value, NotificationKind.System,
                "الطرف الآخر أكّد الاستلام — أكّد من جهتك ليكتمل الطلب", request.Title, request.Id, ct);
        await uow.SaveChangesAsync(ct);
        return Result<RequestDto>.Success(await ToDtoAsync(request, ct));
    }

    public async Task<Result<RequestDto>> CancelAsync(Guid userId, Guid requestId, string reason, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<RequestDto>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        var isParty = userId == request.RequesterId || userId == request.ProviderId;
        if (!isParty) return Result<RequestDto>.Failure(ErrorCodes.Forbidden, "طرفا الطلب فقط يلغيانه");
        if (request.Status == RequestStatus.InProgress && userId != request.RequesterId)
            return Result<RequestDto>.Failure(ErrorCodes.Forbidden, "بعد القبول يلغي صاحب الطلب فقط");
        if (!request.CanTransitionTo(RequestStatus.Cancelled))
            return Result<RequestDto>.Failure(ErrorCodes.InvalidState, "لا يمكن إلغاء طلب في هذه الحالة");
        request.Status = RequestStatus.Cancelled;
        request.CancelledAtUtc = clock.UtcNow;
        request.CancelReason = reason.Trim();
        var pending = offers.Query().Where(o => o.RequestId == requestId
            && o.Status == OfferStatus.Pending).ToList();
        foreach (var o in pending) o.Status = OfferStatus.Rejected;
        var other = userId == request.RequesterId ? request.ProviderId : request.RequesterId;
        if (other is not null)
            await NotifyAsync(other.Value, NotificationKind.System,
                "تم إلغاء الطلب", request.Title, request.Id, ct);
        await uow.SaveChangesAsync(ct);
        return Result<RequestDto>.Success(await ToDtoAsync(request, ct));
    }

    // ---------- Messages (after acceptance only) ----------

    public async Task<Result<IReadOnlyList<MessageDto>>> ListMessagesAsync(Guid userId, Guid requestId, CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<IReadOnlyList<MessageDto>>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        if (userId != request.RequesterId && userId != request.ProviderId)
            return Result<IReadOnlyList<MessageDto>>.Failure(ErrorCodes.Forbidden, "الرسائل بين طرفي الطلب فقط");
        if (request.Status is not (RequestStatus.InProgress or RequestStatus.Completed))
            return Result<IReadOnlyList<MessageDto>>.Failure(ErrorCodes.InvalidState,
                "التراسل يفتح بعد قبول عرض");
        var list = messages.Query().Where(m => m.RequestId == requestId)
            .OrderBy(m => m.CreatedAtUtc).ToList();
        var changed = false;
        foreach (var m in list.Where(m => m.SenderId != userId && m.ReadAtUtc is null))
        {
            m.ReadAtUtc = clock.UtcNow;
            changed = true;
        }
        if (changed) await uow.SaveChangesAsync(ct);
        var ids = list.Select(m => m.Id).ToHashSet();
        var files = attachments is null
            ? new Dictionary<Guid, MessageAttachment>()
            : attachments.Query().Where(a => ids.Contains(a.MessageId)).ToList()
                .ToDictionary(a => a.MessageId);
        var dtos = new List<MessageDto>();
        foreach (var m in list)
        {
            files.TryGetValue(m.Id, out var file);
            dtos.Add(new MessageDto(m.Id, m.RequestId, m.SenderId,
                await mapping.NameOfAsync(m.SenderId, ct), m.Body, m.CreatedAtUtc,
                m.SenderId == userId, m.ReadAtUtc,
                file?.FileName, file?.ContentType, file?.SizeBytes));
        }
        return Result<IReadOnlyList<MessageDto>>.Success(dtos);
    }

    public async Task<Result<MessageDto>> SendMessageAsync(Guid userId, Guid requestId, string body,
        CancellationToken ct = default)
        => await SendMessageAsync(userId, requestId, body, null, null, null, ct);

    /// <summary>Message with an optional image/PDF attachment (type checked by
    /// magic bytes, max 5 MB) — 2026-12-20.</summary>
    public async Task<Result<MessageDto>> SendMessageAsync(Guid userId, Guid requestId, string body,
        string? attachmentFileName, string? attachmentContentType, byte[]? attachmentData,
        CancellationToken ct = default)
    {
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<MessageDto>.Failure(ErrorCodes.NotFound, "الطلب غير موجود");
        if (userId != request.RequesterId && userId != request.ProviderId)
            return Result<MessageDto>.Failure(ErrorCodes.Forbidden, "الرسائل بين طرفي الطلب فقط");
        if (request.Status is not (RequestStatus.InProgress or RequestStatus.Completed))
            return Result<MessageDto>.Failure(ErrorCodes.InvalidState, "التراسل يفتح بعد قبول عرض");
        var hasAttachment = attachmentData is { Length: > 0 };
        if ((string.IsNullOrWhiteSpace(body) && !hasAttachment) || body.Length > 2000)
            return Result<MessageDto>.Failure(ErrorCodes.Validation, "نص الرسالة مطلوب وبحد أقصى 2000 حرف");
        string? detectedType = null;
        if (hasAttachment)
        {
            if (attachmentData!.Length > MaxAttachmentBytes)
                return Result<MessageDto>.Failure(ErrorCodes.Validation,
                    "حجم المرفق أكبر من 5 ميغابايت");
            detectedType = DetectAttachmentType(attachmentData);
            if (detectedType is null)
                return Result<MessageDto>.Failure(ErrorCodes.Validation,
                    "نوع المرفق غير مسموح — الصور (PNG/JPG/WebP) وPDF فقط");
        }
        if (messages.Query().Count(m => m.SenderId == userId
                && m.CreatedAtUtc >= clock.UtcNow.AddHours(-1)) >= MaxMessagesPerHour)
            return Result<MessageDto>.Failure(ErrorCodes.RateLimited,
                $"وصلت لحد الرسائل ({MaxMessagesPerHour} رسالة بالساعة) — انتظر قليلاً");
        if (ProfanityFilter.ContainsProfanity(body))
            return Result<MessageDto>.Failure(ErrorCodes.Profanity, "الرسالة تحتوي ألفاظاً غير مقبولة");
        var other = userId == request.RequesterId ? request.ProviderId!.Value : request.RequesterId;
        if (await IsBlockedEitherWayAsync(userId, other, ct))
            return Result<MessageDto>.Failure(ErrorCodes.Blocked, "لا يمكن التواصل مع هذا المستخدم");
        var message = new Message
        {
            RequestId = requestId, SenderId = userId, Body = body.Trim(), CreatedAtUtc = clock.UtcNow,
        };
        await messages.AddAsync(message, ct);
        MessageAttachment? file = null;
        if (hasAttachment && attachments is not null)
        {
            file = new MessageAttachment
            {
                MessageId = message.Id,
                FileName = Path.GetFileName(attachmentFileName ?? "attachment"),
                ContentType = detectedType!, SizeBytes = attachmentData!.Length,
                Data = attachmentData, CreatedAtUtc = clock.UtcNow,
            };
            await attachments.AddAsync(file, ct);
        }
        await NotifyAsync(other, NotificationKind.Message, "رسالة جديدة", request.Title, request.Id, ct);
        await uow.SaveChangesAsync(ct);
        await EmailAlertAsync(other, "SkillSync — رسالة جديدة",
            $"وصلك رسالة جديدة بخصوص «{request.Title}». افتح المنصة للرد.", ct);
        return Result<MessageDto>.Success(new MessageDto(message.Id, requestId, userId,
            await mapping.NameOfAsync(userId, ct), message.Body, message.CreatedAtUtc, true, null,
            file?.FileName, file?.ContentType, file?.SizeBytes));
    }

    // ---------- Notifications ----------

    public async Task<IReadOnlyList<NotificationDto>> ListNotificationsAsync(Guid userId, CancellationToken ct = default)
    {
        await Task.CompletedTask;
        return notifications.Query().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAtUtc).Take(50).ToList()
            .Select(n => new NotificationDto(n.Id, n.Kind.ToString(), n.Title, n.Body,
                n.RelatedRequestId, n.CreatedAtUtc, n.ReadAtUtc is not null)).ToList();
    }

    public async Task<Result> MarkNotificationsReadAsync(Guid userId, CancellationToken ct = default)
    {
        var unread = notifications.Query()
            .Where(n => n.UserId == userId && n.ReadAtUtc == null).ToList();
        foreach (var n in unread) n.ReadAtUtc = clock.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task NotifyAsync(Guid userId, NotificationKind kind, string title, string body,
        Guid? requestId, CancellationToken ct = default)
    {
        await notifications.AddAsync(new Notification
        {
            UserId = userId, Kind = kind, Title = title, Body = body,
            RelatedRequestId = requestId, CreatedAtUtc = clock.UtcNow,
        }, ct);
        // Live push over SignalR; the stored notification stays the source of truth.
        if (realtime is not null)
        {
            try { await realtime.NotifyUserAsync(userId, kind.ToString(), title, body, requestId, ct); }
            catch { /* a dead socket must not fail the operation */ }
        }
    }

    /// <summary>External e-mail alert via the provider abstraction. Unconfigured
    /// reports not-sent explicitly; it never blocks the in-platform flow.</summary>
    private async Task EmailAlertAsync(Guid userId, string subject, string body, CancellationToken ct)
    {
        if (email is null) return;
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null || string.IsNullOrWhiteSpace(user.Email)) return;
        try { await email.SendAsync(user.Email, subject, body, ct); }
        catch { /* external alerts are best-effort beside stored notifications */ }
    }

    /// <summary>Attachment download for the two parties of the request only.</summary>
    public async Task<(byte[] Data, string ContentType, string FileName)?> DownloadAttachmentAsync(
        Guid userId, Guid messageId, CancellationToken ct = default)
    {
        if (attachments is null) return null;
        var message = await messages.GetByIdAsync(messageId, ct);
        if (message is null) return null;
        var request = await requests.GetByIdAsync(message.RequestId, ct);
        if (request is null || (userId != request.RequesterId && userId != request.ProviderId))
            return null;
        var file = await attachments.FirstOrDefaultAsync(a => a.MessageId == messageId, ct);
        return file is null ? null : (file.Data, file.ContentType, file.FileName);
    }

    /// <summary>Magic-byte type check — the declared content type is not trusted.</summary>
    public static string? DetectAttachmentType(byte[] data)
    {
        if (data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
            return "image/png";
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return "image/jpeg";
        if (data.Length >= 12 && data[0] == (byte)'R' && data[1] == (byte)'I'
            && data[2] == (byte)'F' && data[3] == (byte)'F'
            && data[8] == (byte)'W' && data[9] == (byte)'E'
            && data[10] == (byte)'B' && data[11] == (byte)'P')
            return "image/webp";
        if (data.Length >= 4 && data[0] == (byte)'%' && data[1] == (byte)'P'
            && data[2] == (byte)'D' && data[3] == (byte)'F')
            return "application/pdf";
        return null;
    }

    private async Task<bool> IsBlockedEitherWayAsync(Guid a, Guid b, CancellationToken ct)
        => await blocks.AnyAsync(x => (x.BlockerId == a && x.BlockedId == b)
            || (x.BlockerId == b && x.BlockedId == a), ct);

    public async Task<RequestDto> ToDtoAsync(ServiceRequest r, CancellationToken ct = default)
    {
        var skill = await skills.GetByIdAsync(r.SkillId, ct);
        return new RequestDto(r.Id, r.RequesterId, await mapping.NameOfAsync(r.RequesterId, ct),
            r.TargetProviderId, r.SkillId, skill?.NameAr ?? "—", skill?.NameEn ?? "—",
            r.Title, r.Description, r.ExchangeOffer, r.City, r.Status.ToString(),
            r.ProviderId,
            r.ProviderId is null ? null : await mapping.NameOfAsync(r.ProviderId.Value, ct),
            offers.Query().Count(o => o.RequestId == r.Id), r.CreatedAtUtc, r.CompletedAtUtc,
            r.CompensationType.ToString(), r.BudgetAmount, r.BudgetCurrency?.ToString(),
            r.AgreedAmount, r.AgreedCurrency?.ToString(), r.AgreedExchangeTerms,
            r.RequesterConfirmedAtUtc is not null, r.ProviderConfirmedAtUtc is not null,
            r.OfferDeadlineUtc,
            r.Status == RequestStatus.Open
                && (r.OfferDeadlineUtc is null || clock.UtcNow < r.OfferDeadlineUtc),
            r.IsPendingReview);
    }

    private async Task<OfferDto> ToOfferDtoAsync(Offer o, CancellationToken ct)
    {
        var provider = await users.GetByIdAsync(o.ProviderId, ct);
        var dto = provider is null ? null : await mapping.ToUserDtoAsync(provider, ct);
        return new OfferDto(o.Id, o.RequestId, o.ProviderId, provider?.DisplayName ?? "—",
            provider?.City ?? "", dto?.AverageRating ?? 0, o.Message, o.ExchangeTerms,
            o.Status.ToString(), o.CreatedAtUtc, o.CompensationType.ToString(),
            o.PriceAmount, o.PriceCurrency?.ToString(),
            o.DeliveryDays, o.Terms, dto?.RatingsCount ?? 0);
    }
}
