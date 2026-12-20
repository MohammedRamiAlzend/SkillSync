namespace SkillSync.Application.Dtos;

public sealed record RegisterRequest(string Username, string Email, string Password, string DisplayName, string City);
public sealed record LoginRequest(string UsernameOrEmail, string Password);
public sealed record AuthResponse(string Token, UserDto User, IReadOnlyList<string> Actions);
public sealed record UserDto(Guid Id, string Username, string Email, string DisplayName, string City, string Bio,
    string AvatarColor, bool IsAdmin, double AverageRating, int RatingsCount, int CompletedCount, DateTime CreatedAtUtc,
    string ProfessionalTitle = "", string Phone = "", string PublicSlug = "", string AccentColor = "#173f35",
    string CoverImageUrl = "", bool ShowEmail = false, bool ShowPhone = false, bool HasUploadedCv = false,
    string ModerationStatus = "Approved");
public sealed record UpdateProfileRequest(string DisplayName, string City, string Bio, string AvatarColor);
public sealed record SkillDto(Guid Id, string NameAr, string NameEn, string Category);
public sealed record UserSkillDto(Guid Id, Guid SkillId, string NameAr, string NameEn, string Category,
    string Direction, string Level, string Description, decimal? IndicativePrice, string? PriceCurrency);
public sealed record UpsertUserSkillRequest(Guid SkillId, string Direction, string Level, string Description,
    decimal? IndicativePrice = null, string? PriceCurrency = null);
public sealed record PortfolioItemDto(Guid Id, string Title, string Description, string ImageUrl, string LinkUrl,
    int SortOrder = 0, bool IsPinned = false, IReadOnlyList<Guid>? RelatedSkillIds = null,
    IReadOnlyList<string>? RelatedSkillNames = null);
public sealed record UpsertPortfolioItemRequest(string Title, string Description, string ImageUrl, string LinkUrl,
    IReadOnlyList<Guid>? RelatedSkillIds = null, bool IsPinned = false);
public sealed record ExperienceDto(Guid Id, string Title, string Organization, string Location,
    string StartYearMonth, string EndYearMonth, bool IsCurrent, string Description, int SortOrder);
public sealed record UpsertExperienceRequest(string Title, string Organization, string Location,
    string StartYearMonth, string EndYearMonth, bool IsCurrent, string Description);
/// <summary>How the owner arranged their public profile (2026-12-20).</summary>
public sealed record ProfileLayoutDto(IReadOnlyList<string> SectionOrder, IReadOnlyList<string> HiddenSections,
    string AccentColor, string CoverImageUrl, string ProfessionalTitle, string PublicSlug);
public sealed record UpdateProfileLayoutRequest(IReadOnlyList<string> SectionOrder,
    IReadOnlyList<string> HiddenSections, string AccentColor, string CoverImageUrl,
    string ProfessionalTitle, string Phone, bool ShowEmail, bool ShowPhone);
public sealed record ReorderRequest(IReadOnlyList<Guid> OrderedIds);
public sealed record PublicProfileDto(UserDto User, IReadOnlyList<UserSkillDto> Offered, IReadOnlyList<UserSkillDto> Wanted,
    IReadOnlyList<PortfolioItemDto> Portfolio, IReadOnlyList<RatingDto> Ratings, bool IsBlockedByMe,
    IReadOnlyList<ExperienceDto>? Experiences = null, ProfileLayoutDto? Layout = null);
public sealed record DiscoveryCardDto(UserDto User, IReadOnlyList<UserSkillDto> Offered, IReadOnlyList<UserSkillDto> Wanted,
    int MatchScore, string MatchReason);
public sealed record CreateRequestRequest(Guid SkillId, string Title, string Description, string ExchangeOffer,
    string City, Guid? TargetProviderId, string CompensationType = "Exchange",
    decimal? BudgetAmount = null, string? BudgetCurrency = null, DateTime? OfferDeadlineUtc = null);
public sealed record RequestDto(Guid Id, Guid RequesterId, string RequesterName, Guid? TargetProviderId,
    Guid SkillId, string SkillNameAr, string SkillNameEn, string Title, string Description, string ExchangeOffer,
    string City, string Status, Guid? ProviderId, string? ProviderName, int OffersCount, DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc, string CompensationType, decimal? BudgetAmount, string? BudgetCurrency,
    decimal? AgreedAmount, string? AgreedCurrency, string AgreedExchangeTerms,
    bool RequesterConfirmed, bool ProviderConfirmed, DateTime? OfferDeadlineUtc = null,
    bool IsBiddingOpen = true, bool IsPendingReview = false);
public sealed record CreateOfferRequest(string Message, string ExchangeTerms,
    string CompensationType = "Exchange", decimal? PriceAmount = null, string? PriceCurrency = null,
    int DeliveryDays = 7, string Terms = "");
public sealed record OfferDto(Guid Id, Guid RequestId, Guid ProviderId, string ProviderName, string ProviderCity,
    double ProviderRating, string Message, string ExchangeTerms, string Status, DateTime CreatedAtUtc,
    string CompensationType, decimal? PriceAmount, string? PriceCurrency,
    int DeliveryDays = 7, string Terms = "", int ProviderRatingsCount = 0);
public sealed record RequestDetailDto(RequestDto Request, IReadOnlyList<OfferDto> Offers, bool CanMessage, bool CanRate, bool HasRated);
public sealed record CancelRequestRequest(string Reason);
public sealed record SendMessageRequest(string Body);
public sealed record MessageDto(Guid Id, Guid RequestId, Guid SenderId, string SenderName, string Body,
    DateTime CreatedAtUtc, bool IsMine, DateTime? ReadAtUtc,
    string? AttachmentFileName = null, string? AttachmentContentType = null,
    long? AttachmentSizeBytes = null);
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
    bool IsSuspended, bool IsHidden, int RequestsCount, int ReportsAgainst, DateTime CreatedAtUtc,
    string ModerationStatus = "Approved");
public sealed record AdminStatsDto(int Users, int Skills, int OpenRequests, int InProgressRequests,
    int CompletedRequests, int Offers, int Messages, int Ratings, int OpenReports, int SystemLogs);
public sealed record SystemLogDto(Guid Id, DateTime TimestampUtc, string Level, string Category, string Message,
    string? ExceptionType, string? RequestMethod, string? RequestPath, int? StatusCode, Guid? UserId);
public sealed record CreateSkillRequest(string NameAr, string NameEn, string Category);

/// <summary>Admin growth/activity insights (2026-12-20).</summary>
public sealed record AdminInsightsDto(
    IReadOnlyList<DailyActivityDto> Last14Days,
    int PendingReviewUsers, int OpenAbuseFlags,
    double CompletionRate, double AverageRating,
    int NewUsersLast7Days, int NewRequestsLast7Days, int ActiveUsersLast7Days);
public sealed record DailyActivityDto(string Date, int NewUsers, int NewRequests,
    int NewOffers, int NewMessages);
public sealed record AbuseFlagDto(Guid Id, string Kind, Guid UserAId, string UserAName,
    Guid UserBId, string UserBName, string Detail, string Status, DateTime CreatedAtUtc);
public sealed record ResolveAbuseFlagRequest(string Status);
/// <summary>Public landing page data for visitors before registration.</summary>
public sealed record LandingDto(int ProvidersCount, int SkillsCount, int OpenRequestsCount,
    int CompletedCount, IReadOnlyList<LandingProviderDto> FeaturedProviders,
    IReadOnlyList<LandingRequestDto> OpenRequests, IReadOnlyList<string> SkillCategories);
public sealed record LandingProviderDto(string DisplayName, string City, string ProfessionalTitle,
    double AverageRating, int RatingsCount, IReadOnlyList<string> OfferedSkills);
public sealed record LandingRequestDto(string Title, string SkillNameAr, string City,
    string CompensationType, decimal? BudgetAmount, string? BudgetCurrency);
