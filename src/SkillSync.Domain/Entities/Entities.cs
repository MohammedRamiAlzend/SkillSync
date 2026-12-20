namespace SkillSync.Domain.Entities;

public enum SkillDirection { Offered = 1, Wanted = 2 }
public enum SkillLevel { Beginner = 1, Intermediate = 2, Advanced = 3, Expert = 4 }
public enum RequestStatus { Open = 1, InProgress = 2, Completed = 3, Cancelled = 4, Hidden = 5 }
public enum OfferStatus { Pending = 1, Accepted = 2, Rejected = 3, Withdrawn = 4 }
public enum ReportStatus { Open = 1, Reviewed = 2, Dismissed = 3 }
public enum CompensationType { Exchange = 1, Money = 2, Either = 3 }
public enum Currency { Syp = 1, Usd = 2 }
public enum NotificationKind { OfferReceived = 1, OfferAccepted = 2, OfferRejected = 3, Message = 4, Completed = 5, Rating = 6, System = 7 }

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
    public bool IsAdmin { get; set; }
    public bool IsSuspended { get; set; }
    public bool IsHidden { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}

public sealed class Skill : Entity
{
    public string NameAr { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Category { get; set; } = "";
    public bool IsActive { get; set; } = true;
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
    public RequestStatus Status { get; set; } = RequestStatus.Open;
    public Guid? AcceptedOfferId { get; set; }
    public Guid? ProviderId { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string CancelReason { get; set; } = "";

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
