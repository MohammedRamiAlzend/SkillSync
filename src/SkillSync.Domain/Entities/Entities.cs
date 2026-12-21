namespace SkillSync.Domain.Entities;

public enum SkillDirection { Offered = 1, Wanted = 2 }
public enum SkillLevel { Beginner = 1, Intermediate = 2, Advanced = 3, Expert = 4 }
public enum RequestStatus { Open = 1, InProgress = 2, Completed = 3, Cancelled = 4, Hidden = 5 }
public enum OfferStatus { Pending = 1, Accepted = 2, Rejected = 3, Withdrawn = 4 }
public enum ReportStatus { Open = 1, Reviewed = 2, Dismissed = 3 }
public enum CompensationType { Exchange = 1, Money = 2, Either = 3 }
public enum Currency { Syp = 1, Usd = 2 }
public enum NotificationKind { OfferReceived = 1, OfferAccepted = 2, OfferRejected = 3, Message = 4, Completed = 5, Rating = 6, System = 7, TenderPublished = 8 }
/// <summary>New accounts' content is reviewed before it is published (2026-12-20).</summary>
public enum ModerationStatus { PendingReview = 1, Approved = 2, Rejected = 3 }
public enum AbuseFlagStatus { Open = 1, Dismissed = 2, Confirmed = 3 }

public abstract class Entity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>One account is both a provider and a requester (settled decision 2).</summary>
public sealed class User : Entity
{
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string City { get; set; } = "";
    public string Bio { get; set; } = "";
    public string AvatarColor { get; set; } = "#0f766e";
    /// <summary>Free professional headline shown on the public profile (2026-12-20).</summary>
    public string ProfessionalTitle { get; set; } = "";
    public string Phone { get; set; } = "";
    /// <summary>Short public profile slug, e.g. /p/layla.design — unique.</summary>
    public string PublicSlug { get; set; } = "";
    /// <summary>Accent colour chosen from the platform palette.</summary>
    public string AccentColor { get; set; } = "#173f35";
    public string CoverImageUrl { get; set; } = "";
    /// <summary>Contact details stay private unless the owner enables them.</summary>
    public bool ShowEmail { get; set; }
    public bool ShowPhone { get; set; }
    /// <summary>Ordered profile sections, comma-separated keys.</summary>
    public string SectionOrder { get; set; } = "about,skills,portfolio,experience,ratings";
    public string HiddenSections { get; set; } = "";
    /// <summary>Uploaded ready-made CV (PDF, max 5 MB), stored with the profile.</summary>
    public string CvFileName { get; set; } = "";
    public long CvSizeBytes { get; set; }
    public byte[]? CvData { get; set; }
    public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Approved;
    /// <summary>Normalized Arabic search text (name, city, title, bio).</summary>
    public string SearchText { get; set; } = "";
    public bool IsAdmin { get; set; }
    public bool IsSuspended { get; set; }
    public bool IsHidden { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}

/// <summary>Linked external sign-in (Google/GitHub OAuth, 2026-12-21).
/// One row per provider identity; a user may link both providers.</summary>
public sealed class ExternalLogin : Entity
{
    public Guid UserId { get; set; }
    /// <summary>"google" or "github".</summary>
    public string Provider { get; set; } = "";
    /// <summary>The provider's stable user id (Google sub / GitHub id).</summary>
    public string ProviderUserId { get; set; } = "";
    public string Email { get; set; } = "";
}

public sealed class Skill : Entity
{
    public string NameAr { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Category { get; set; } = "";
    public bool IsActive { get; set; } = true;
    /// <summary>Normalized Arabic/English search text for suggestions.</summary>
    public string SearchText { get; set; } = "";
}

public sealed class UserSkill : Entity
{
    public Guid UserId { get; set; }
    public Guid SkillId { get; set; }
    public SkillDirection Direction { get; set; }
    public SkillLevel Level { get; set; } = SkillLevel.Intermediate;
    public string Description { get; set; } = "";
    /// <summary>Optional indicative price for an offered skill (decision 2026-12-20).</summary>
    public decimal? IndicativePrice { get; set; }
    public Currency? PriceCurrency { get; set; }
}

public sealed class PortfolioItem : Entity
{
    public Guid UserId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public string LinkUrl { get; set; } = "";
    /// <summary>Manual order on the public profile; pinned items lead (max 3).</summary>
    public int SortOrder { get; set; }
    public bool IsPinned { get; set; }
    /// <summary>Related skill ids, comma-separated GUIDs.</summary>
    public string RelatedSkillIds { get; set; } = "";
}

/// <summary>Work experience entry shown on the profile and in the ATS CV.</summary>
public sealed class Experience : Entity
{
    public Guid UserId { get; set; }
    public string Title { get; set; } = "";
    public string Organization { get; set; } = "";
    public string Location { get; set; } = "";
    /// <summary>yyyy-MM</summary>
    public string StartYearMonth { get; set; } = "";
    /// <summary>yyyy-MM, empty when current.</summary>
    public string EndYearMonth { get; set; } = "";
    public bool IsCurrent { get; set; }
    public string Description { get; set; } = "";
    public int SortOrder { get; set; }
}

/// <summary>
/// A service request. Open requests collect offers; accepting one offer moves
/// the request to InProgress and unlocks messaging between the two parties.
/// </summary>
public sealed class ServiceRequest : Entity
{
    public Guid RequesterId { get; set; }
    public Guid? TargetProviderId { get; set; }
    public Guid SkillId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>What the requester offers in exchange, when exchange is accepted.</summary>
    public string ExchangeOffer { get; set; } = "";
    /// <summary>Exchange, money, or either — settled 2026-12-20. Money is paid
    /// outside the platform; the platform holds no funds and gives no guarantee.</summary>
    public CompensationType CompensationType { get; set; } = CompensationType.Exchange;
    public decimal? BudgetAmount { get; set; }
    public Currency? BudgetCurrency { get; set; }
    /// <summary>Agreed terms snapshot from the accepted offer, shown to both parties.</summary>
    public decimal? AgreedAmount { get; set; }
    public Currency? AgreedCurrency { get; set; }
    public string AgreedExchangeTerms { get; set; } = "";
    /// <summary>Both parties confirm receipt before a request completes.</summary>
    public DateTime? RequesterConfirmedAtUtc { get; set; }
    public DateTime? ProviderConfirmedAtUtc { get; set; }
    public string City { get; set; } = "";
    /// <summary>Tender deadline: offers close automatically after this (2026-12-20).
    /// Null = no deadline. The requester may still award an existing offer after it.</summary>
    public DateTime? OfferDeadlineUtc { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Open;
    public Guid? AcceptedOfferId { get; set; }
    public Guid? ProviderId { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string CancelReason { get; set; } = "";
    /// <summary>Created while the requester's account awaited review: not
    /// published (not listed, no tender notifications) until approval.</summary>
    public bool IsPendingReview { get; set; }

    public bool CanTransitionTo(RequestStatus next) => (Status, next) switch
    {
        (RequestStatus.Open, RequestStatus.InProgress) => true,
        (RequestStatus.Open, RequestStatus.Cancelled) => true,
        (RequestStatus.Open, RequestStatus.Hidden) => true,
        (RequestStatus.InProgress, RequestStatus.Completed) => true,
        (RequestStatus.InProgress, RequestStatus.Cancelled) => true,
        (RequestStatus.InProgress, RequestStatus.Hidden) => true,
        _ => false,
    };
}

public sealed class Offer : Entity
{
    public Guid RequestId { get; set; }
    public Guid ProviderId { get; set; }
    public string Message { get; set; } = "";
    public string ExchangeTerms { get; set; } = "";
    /// <summary>Exchange or Money (never Either on an offer).</summary>
    public CompensationType CompensationType { get; set; } = CompensationType.Exchange;
    public decimal? PriceAmount { get; set; }
    public Currency? PriceCurrency { get; set; }
    /// <summary>Promised delivery time in days — an award criterion (2026-12-20).</summary>
    public int DeliveryDays { get; set; } = 7;
    /// <summary>Offer terms (revisions, payment split, scope limits).</summary>
    public string Terms { get; set; } = "";
    public OfferStatus Status { get; set; } = OfferStatus.Pending;
}

/// <summary>Messages exist only after an offer is accepted (settled decision 6).</summary>
public sealed class Message : Entity
{
    public Guid RequestId { get; set; }
    public Guid SenderId { get; set; }
    public string Body { get; set; } = "";
    public DateTime? ReadAtUtc { get; set; }
}

/// <summary>File attached to a message (image or PDF, max 5 MB, type checked
/// by magic bytes). Stored with the message like the uploaded CV.</summary>
public sealed class MessageAttachment : Entity
{
    public Guid MessageId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public byte[] Data { get; set; } = [];
}

/// <summary>Suspicious pattern flagged for admin review, e.g. reciprocal
/// five-star ratings between the same pair of accounts (2026-12-20).</summary>
public sealed class AbuseFlag : Entity
{
    public string Kind { get; set; } = "";
    public Guid UserAId { get; set; }
    public Guid UserBId { get; set; }
    public Guid? RelatedRatingId { get; set; }
    public string Detail { get; set; } = "";
    public AbuseFlagStatus Status { get; set; } = AbuseFlagStatus.Open;
}

public sealed class Notification : Entity
{
    public Guid UserId { get; set; }
    public NotificationKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public Guid? RelatedRequestId { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

/// <summary>Ratings are allowed only after completion, once per direction.</summary>
public sealed class Rating : Entity
{
    public Guid RequestId { get; set; }
    public Guid RaterId { get; set; }
    public Guid RateeId { get; set; }
    public int Stars { get; set; }
    public string Comment { get; set; } = "";
    public bool IsHidden { get; set; }
}

public sealed class Report : Entity
{
    public Guid ReporterId { get; set; }
    public Guid ReportedUserId { get; set; }
    public Guid? RelatedRequestId { get; set; }
    public string Reason { get; set; } = "";
    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public string AdminNote { get; set; } = "";
}

public sealed class Block : Entity
{
    public Guid BlockerId { get; set; }
    public Guid BlockedId { get; set; }
}

/// <summary>Database error log — mandatory in every system (Rami, 2026-12-12).</summary>
public sealed class SystemLog : Entity
{
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public string Level { get; set; } = "Error";
    public string Category { get; set; } = "";
    public string Message { get; set; } = "";
    public string? ExceptionType { get; set; }
    public string? StackTrace { get; set; }
    public string? RequestMethod { get; set; }
    public string? RequestPath { get; set; }
    public int? StatusCode { get; set; }
    public Guid? UserId { get; set; }
    public string? CorrelationId { get; set; }
    public string? RemoteIp { get; set; }
}
