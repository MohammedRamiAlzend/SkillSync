namespace SkillSync.Application.Dtos;

public sealed record RegisterRequest(string Username, string Email, string Password, string DisplayName, string City);
public sealed record LoginRequest(string UsernameOrEmail, string Password);
public sealed record AuthResponse(string Token, UserDto User, IReadOnlyList<string> Actions);
public sealed record UserDto(Guid Id, string Username, string Email, string DisplayName, string City, string Bio,
    string AvatarColor, bool IsAdmin, double AverageRating, int RatingsCount, int CompletedCount, DateTime CreatedAtUtc);
public sealed record UpdateProfileRequest(string DisplayName, string City, string Bio, string AvatarColor);
public sealed record SkillDto(Guid Id, string NameAr, string NameEn, string Category);
public sealed record UserSkillDto(Guid Id, Guid SkillId, string NameAr, string NameEn, string Category,
    string Direction, string Level, string Description, decimal? IndicativePrice, string? PriceCurrency);
public sealed record UpsertUserSkillRequest(Guid SkillId, string Direction, string Level, string Description,
    decimal? IndicativePrice = null, string? PriceCurrency = null);
public sealed record PortfolioItemDto(Guid Id, string Title, string Description, string ImageUrl, string LinkUrl);
public sealed record UpsertPortfolioItemRequest(string Title, string Description, string ImageUrl, string LinkUrl);
public sealed record PublicProfileDto(UserDto User, IReadOnlyList<UserSkillDto> Offered, IReadOnlyList<UserSkillDto> Wanted,
    IReadOnlyList<PortfolioItemDto> Portfolio, IReadOnlyList<RatingDto> Ratings, bool IsBlockedByMe);
public sealed record DiscoveryCardDto(UserDto User, IReadOnlyList<UserSkillDto> Offered, IReadOnlyList<UserSkillDto> Wanted,
    int MatchScore, string MatchReason);
public sealed record CreateRequestRequest(Guid SkillId, string Title, string Description, string ExchangeOffer,
    string City, Guid? TargetProviderId, string CompensationType = "Exchange",
    decimal? BudgetAmount = null, string? BudgetCurrency = null);
public sealed record RequestDto(Guid Id, Guid RequesterId, string RequesterName, Guid? TargetProviderId,
    Guid SkillId, string SkillNameAr, string SkillNameEn, string Title, string Description, string ExchangeOffer,
    string City, string Status, Guid? ProviderId, string? ProviderName, int OffersCount, DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc, string CompensationType, decimal? BudgetAmount, string? BudgetCurrency,
    decimal? AgreedAmount, string? AgreedCurrency, string AgreedExchangeTerms,
    bool RequesterConfirmed, bool ProviderConfirmed);
public sealed record CreateOfferRequest(string Message, string ExchangeTerms,
    string CompensationType = "Exchange", decimal? PriceAmount = null, string? PriceCurrency = null);
public sealed record OfferDto(Guid Id, Guid RequestId, Guid ProviderId, string ProviderName, string ProviderCity,
    double ProviderRating, string Message, string ExchangeTerms, string Status, DateTime CreatedAtUtc,
    string CompensationType, decimal? PriceAmount, string? PriceCurrency);
public sealed record RequestDetailDto(RequestDto Request, IReadOnlyList<OfferDto> Offers, bool CanMessage, bool CanRate, bool HasRated);
public sealed record CancelRequestRequest(string Reason);
public sealed record SendMessageRequest(string Body);
public sealed record MessageDto(Guid Id, Guid RequestId, Guid SenderId, string SenderName, string Body,
    DateTime CreatedAtUtc, bool IsMine, DateTime? ReadAtUtc);
public sealed record NotificationDto(Guid Id, string Kind, string Title, string Body, Guid? RelatedRequestId,
    DateTime CreatedAtUtc, bool IsRead);
public sealed record CreateRatingRequest(int Stars, string Comment);
public sealed record RatingDto(Guid Id, Guid RequestId, Guid RaterId, string RaterName, Guid RateeId,
    int Stars, string Comment, DateTime CreatedAtUtc);
public sealed record CreateReportRequest(Guid ReportedUserId, Guid? RelatedRequestId, string Reason);
public sealed record ReportDto(Guid Id, Guid ReporterId, string ReporterName, Guid ReportedUserId, string ReportedName,
    Guid? RelatedRequestId, string Reason, string Status, string AdminNote, DateTime CreatedAtUtc);
public sealed record ResolveReportRequest(string Status, string AdminNote);
public sealed record AdminUserDto(Guid Id, string Username, string DisplayName, string City, bool IsAdmin,
    bool IsSuspended, bool IsHidden, int RequestsCount, int ReportsAgainst, DateTime CreatedAtUtc);
public sealed record AdminStatsDto(int Users, int Skills, int OpenRequests, int InProgressRequests,
    int CompletedRequests, int Offers, int Messages, int Ratings, int OpenReports, int SystemLogs);
public sealed record SystemLogDto(Guid Id, DateTime TimestampUtc, string Level, string Category, string Message,
    string? ExceptionType, string? RequestMethod, string? RequestPath, int? StatusCode, Guid? UserId);
public sealed record CreateSkillRequest(string NameAr, string NameEn, string Category);
