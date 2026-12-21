using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using SkillSync.Api.Middleware;
using SkillSync.Application.Dtos;
using SkillSync.Application.Permissions;
using SkillSync.Application.Services;

namespace SkillSync.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AuthService auth, ExternalAuthService external, IConfiguration config)
    : ApiControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest req, CancellationToken ct)
        => FromResult(await auth.RegisterAsync(req, ct));

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req, CancellationToken ct)
        => FromResult(await auth.LoginAsync(req, ct));

    /// <summary>Which external providers are configured (button visibility).</summary>
    [HttpGet("external/providers")]
    public IActionResult ExternalProviders() => Ok(
        external.Providers().Select(p => new { provider = p.Provider, configured = p.Configured }));

    /// <summary>Starts Google/GitHub sign-in: redirects to the provider.</summary>
    [HttpGet("external/{provider}/start")]
    public IActionResult ExternalStart(string provider)
    {
        var found = external.FindProvider(provider);
        if (found is null || !found.IsConfigured)
            return Redirect($"{FrontendBase()}/#authError="
                + Uri.EscapeDataString("الدخول بهذه الجهة غير مفعّل حالياً"));
        return Redirect(found.BuildAuthorizeUrl(CreateState(), CallbackUri(provider)));
    }

    /// <summary>OAuth callback: resolves/links/creates the account, then
    /// returns to the web app with the session in the URL fragment.</summary>
    [HttpGet("external/{provider}/callback")]
    public async Task<IActionResult> ExternalCallback(
        string provider, [FromQuery] string? code, [FromQuery] string? state,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code) || !ValidateState(state))
            return Redirect($"{FrontendBase()}/#authError="
                + Uri.EscapeDataString("تعذّر إتمام الدخول، حاول مرة أخرى"));
        var result = await external.SignInAsync(provider, code, CallbackUri(provider), ct);
        if (!result.IsSuccess)
            return Redirect($"{FrontendBase()}/#authError="
                + Uri.EscapeDataString(result.ErrorMessage ?? "تعذّر إتمام الدخول"));
        var actions = Uri.EscapeDataString(
            System.Text.Json.JsonSerializer.Serialize(result.Value!.Actions));
        return Redirect($"{FrontendBase()}/#auth={result.Value.Token}&actions={actions}");
    }

    private string FrontendBase() =>
        (config["OAuth:FrontendBaseUrl"] ?? "http://localhost:5173").TrimEnd('/');

    private string CallbackUri(string provider) =>
        $"{Request.Scheme}://{Request.Host}/api/auth/external/{provider.ToLowerInvariant()}/callback";

    // Stateless CSRF state: nonce + expiry, HMAC-signed with the JWT key.
    private string CreateState()
    {
        var payload = $"{Guid.NewGuid():N}.{DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds()}";
        return $"{payload}.{Sign(payload)}";
    }

    private bool ValidateState(string? state)
    {
        if (string.IsNullOrWhiteSpace(state)) return false;
        var parts = state.Split('.');
        if (parts.Length != 3) return false;
        var payload = $"{parts[0]}.{parts[1]}";
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(Sign(payload)), Encoding.UTF8.GetBytes(parts[2])))
            return false;
        return long.TryParse(parts[1], out var expiry)
               && DateTimeOffset.UtcNow.ToUnixTimeSeconds() <= expiry;
    }

    private string Sign(string payload)
    {
        var key = Encoding.UTF8.GetBytes(config["Jwt:Key"] ?? "");
        return Convert.ToHexString(
            HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    [HttpGet("me")]
    [RequireAction(Actions.ProfileViewOwn)]
    public async Task<IActionResult> Me(CancellationToken ct)
        => FromResult(await auth.MeAsync(User.UserId(), ct));
}

[ApiController]
[Route("api")]
public sealed class ProfilesController(ProfileService profiles, DiscoveryService discovery, PortfolioService portfolio) : ApiControllerBase
{
    [HttpGet("skills")]
    [RequireAction(Actions.DiscoverySearch)]
    public async Task<IActionResult> Skills(CancellationToken ct)
        => Ok(await profiles.ListSkillsAsync(ct));

    /// <summary>Skill suggestions while typing (Arabic-normalized).</summary>
    [HttpGet("skills/suggest")]
    [RequireAction(Actions.DiscoverySearch)]
    public IActionResult SuggestSkills([FromQuery] string? q)
        => Ok(profiles.SuggestSkills(q));

    [HttpGet("profiles/{userId:guid}")]
    [RequireAction(Actions.DiscoverySearch)]
    public async Task<IActionResult> Profile(Guid userId, CancellationToken ct)
        => FromResult(await profiles.GetProfileAsync(User.UserId(), userId, ct));

    [HttpPut("profile")]
    [RequireAction(Actions.ProfileEditOwn)]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest req, CancellationToken ct)
        => FromResult(await profiles.UpdateProfileAsync(User.UserId(), req, ct));

    [HttpPost("profile/skills")]
    [RequireAction(Actions.SkillsManageOwn)]
    public async Task<IActionResult> UpsertSkill(UpsertUserSkillRequest req, CancellationToken ct)
        => FromResult(await profiles.UpsertUserSkillAsync(User.UserId(), req, ct));

    [HttpDelete("profile/skills/{id:guid}")]
    [RequireAction(Actions.SkillsManageOwn)]
    public async Task<IActionResult> RemoveSkill(Guid id, CancellationToken ct)
        => FromResult(await profiles.RemoveUserSkillAsync(User.UserId(), id, ct));

    [HttpPost("profile/portfolio")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> AddPortfolio(UpsertPortfolioItemRequest req, CancellationToken ct)
        => FromResult(await profiles.AddPortfolioItemAsync(User.UserId(), req, ct));

    [HttpDelete("profile/portfolio/{id:guid}")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> RemovePortfolio(Guid id, CancellationToken ct)
        => FromResult(await profiles.RemovePortfolioItemAsync(User.UserId(), id, ct));

    [HttpPut("profile/portfolio/{id:guid}")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> UpdatePortfolio(Guid id, UpsertPortfolioItemRequest req, CancellationToken ct)
        => FromResult(await profiles.UpdatePortfolioItemAsync(User.UserId(), id, req, ct));

    [HttpPost("profile/portfolio/reorder")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> ReorderPortfolio(ReorderRequest req, CancellationToken ct)
        => FromResult(await portfolio.ReorderPortfolioAsync(User.UserId(), req, ct));

    [HttpPost("profile/portfolio/{id:guid}/pin")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> PinPortfolio(Guid id, CancellationToken ct)
        => FromResult(await portfolio.SetPinnedAsync(User.UserId(), id, true, ct));

    [HttpDelete("profile/portfolio/{id:guid}/pin")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> UnpinPortfolio(Guid id, CancellationToken ct)
        => FromResult(await portfolio.SetPinnedAsync(User.UserId(), id, false, ct));

    [HttpPut("profile/layout")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> UpdateLayout(UpdateProfileLayoutRequest req, CancellationToken ct)
        => FromResult(await portfolio.UpdateLayoutAsync(User.UserId(), req, ct));

    [HttpGet("p/{slug}")]
    [RequireAction(Actions.DiscoverySearch)]
    public async Task<IActionResult> PublicBySlug(string slug, CancellationToken ct)
        => FromResult(await portfolio.GetBySlugAsync(User.UserId(), slug, ct));

    [HttpPost("profile/experiences")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> AddExperience(UpsertExperienceRequest req, CancellationToken ct)
        => FromResult(await portfolio.AddExperienceAsync(User.UserId(), req, ct));

    [HttpPut("profile/experiences/{id:guid}")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> UpdateExperience(Guid id, UpsertExperienceRequest req, CancellationToken ct)
        => FromResult(await portfolio.UpdateExperienceAsync(User.UserId(), id, req, ct));

    [HttpDelete("profile/experiences/{id:guid}")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> RemoveExperience(Guid id, CancellationToken ct)
        => FromResult(await portfolio.RemoveExperienceAsync(User.UserId(), id, ct));

    [HttpPost("profile/experiences/reorder")]
    [RequireAction(Actions.PortfolioManageOwn)]
    public async Task<IActionResult> ReorderExperiences(ReorderRequest req, CancellationToken ct)
        => FromResult(await portfolio.ReorderExperiencesAsync(User.UserId(), req, ct));

    [HttpPost("profile/cv")]
    [RequireAction(Actions.CvManageOwn)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UploadCv(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { code = "validation", message = "اختر ملف السيرة الذاتية" });
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return FromResult(await portfolio.UploadCvAsync(
            User.UserId(), file.FileName, file.ContentType, stream.ToArray(), ct));
    }

    [HttpDelete("profile/cv")]
    [RequireAction(Actions.CvManageOwn)]
    public async Task<IActionResult> RemoveCv(CancellationToken ct)
        => FromResult(await portfolio.RemoveCvAsync(User.UserId(), ct));

    [HttpGet("profiles/{userId:guid}/cv")]
    [RequireAction(Actions.DiscoverySearch)]
    public async Task<IActionResult> DownloadCv(Guid userId, CancellationToken ct)
    {
        var cv = await portfolio.DownloadUploadedCvAsync(userId, ct);
        return cv is null
            ? NotFound(new { code = "not_found", message = "لا توجد سيرة ذاتية مرفوعة" })
            : File(cv.Value.Data, "application/pdf", cv.Value.FileName);
    }

    [HttpGet("profile/cv/generate")]
    [RequireAction(Actions.CvManageOwn)]
    public async Task<IActionResult> GenerateCv([FromQuery] string format, CancellationToken ct)
    {
        var result = await portfolio.GenerateCvAsync(User.UserId(), format ?? "pdf", ct);
        return result.IsSuccess
            ? File(result.Value.Data, result.Value.ContentType, result.Value.FileName)
            : FromResult(result);
    }

    [HttpGet("discovery")]
    [RequireAction(Actions.DiscoverySearch)]
    public async Task<IActionResult> Search(
        [FromQuery] string? query, [FromQuery] Guid? skillId,
        [FromQuery] string? city, [FromQuery] double? minRating, CancellationToken ct)
        => Ok(await discovery.SearchAsync(User.UserId(), query, skillId, city, minRating, ct));

    [HttpGet("discovery/matches")]
    [RequireAction(Actions.DiscoveryMatches)]
    public async Task<IActionResult> Matches(CancellationToken ct)
        => Ok(await discovery.SuggestedMatchesAsync(User.UserId(), ct));
}

[ApiController]
[Route("api/requests")]
public sealed class RequestsController(RequestService requests, TrustService trust) : ApiControllerBase
{
    [HttpPost]
    [RequireAction(Actions.RequestsCreate)]
    public async Task<IActionResult> Create(CreateRequestRequest req, CancellationToken ct)
        => FromResult(await requests.CreateAsync(User.UserId(), req, ct));

    [HttpGet("open")]
    [RequireAction(Actions.DiscoverySearch)]
    public async Task<IActionResult> Open([FromQuery] Guid? skillId, [FromQuery] string? city, CancellationToken ct)
        => Ok(await requests.ListOpenAsync(User.UserId(), skillId, city, ct));

    [HttpGet("mine")]
    [RequireAction(Actions.RequestsViewOwn)]
    public async Task<IActionResult> Mine(CancellationToken ct)
        => Ok(await requests.ListMineAsync(User.UserId(), ct));

    [HttpGet("{id:guid}")]
    [RequireAction(Actions.RequestsViewOwn)]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
        => FromResult(await requests.GetDetailAsync(User.UserId(), id, ct));

    [HttpPost("{id:guid}/offers")]
    [RequireAction(Actions.OffersCreate)]
    public async Task<IActionResult> CreateOffer(Guid id, CreateOfferRequest req, CancellationToken ct)
        => FromResult(await requests.CreateOfferAsync(User.UserId(), id, req, ct));

    [HttpPost("{id:guid}/offers/{offerId:guid}/accept")]
    [RequireAction(Actions.OffersRespond)]
    public async Task<IActionResult> Accept(Guid id, Guid offerId, CancellationToken ct)
        => FromResult(await requests.AcceptOfferAsync(User.UserId(), id, offerId, ct));

    [HttpPost("{id:guid}/offers/{offerId:guid}/reject")]
    [RequireAction(Actions.OffersRespond)]
    public async Task<IActionResult> Reject(Guid id, Guid offerId, CancellationToken ct)
        => FromResult(await requests.RejectOfferAsync(User.UserId(), id, offerId, ct));

    [HttpPost("offers/{offerId:guid}/withdraw")]
    [RequireAction(Actions.OffersCreate)]
    public async Task<IActionResult> Withdraw(Guid offerId, CancellationToken ct)
        => FromResult(await requests.WithdrawOfferAsync(User.UserId(), offerId, ct));

    [HttpPost("{id:guid}/complete")]
    [RequireAction(Actions.RequestsCompleteOwn)]
    public async Task<IActionResult> Complete(Guid id, CancellationToken ct)
        => FromResult(await requests.CompleteAsync(User.UserId(), id, ct));

    [HttpPost("{id:guid}/cancel")]
    [RequireAction(Actions.RequestsCancelOwn)]
    public async Task<IActionResult> Cancel(Guid id, CancelRequestRequest req, CancellationToken ct)
        => FromResult(await requests.CancelAsync(User.UserId(), id, req.Reason ?? "", ct));

    [HttpGet("{id:guid}/messages")]
    [RequireAction(Actions.MessagesView)]
    public async Task<IActionResult> Messages(Guid id, CancellationToken ct)
        => FromResult(await requests.ListMessagesAsync(User.UserId(), id, ct));

    [HttpPost("{id:guid}/messages")]
    [RequireAction(Actions.MessagesSend)]
    public async Task<IActionResult> SendMessage(Guid id, SendMessageRequest req, CancellationToken ct)
        => FromResult(await requests.SendMessageAsync(User.UserId(), id, req.Body ?? "", ct));

    /// <summary>Message with an image/PDF attachment (multipart, max 5 MB).</summary>
    [HttpPost("{id:guid}/messages/attachment")]
    [RequireAction(Actions.MessagesSend)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> SendMessageWithAttachment(
        Guid id, [FromForm] string? body, IFormFile? file, CancellationToken ct)
    {
        byte[]? data = null;
        if (file is { Length: > 0 })
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream, ct);
            data = stream.ToArray();
        }
        return FromResult(await requests.SendMessageAsync(User.UserId(), id, body ?? "",
            file?.FileName, file?.ContentType, data, ct));
    }

    [HttpGet("messages/{messageId:guid}/attachment")]
    [RequireAction(Actions.MessagesView)]
    public async Task<IActionResult> DownloadAttachment(Guid messageId, CancellationToken ct)
    {
        var file = await requests.DownloadAttachmentAsync(User.UserId(), messageId, ct);
        return file is null
            ? NotFound(new { code = "not_found", message = "المرفق غير موجود" })
            : File(file.Value.Data, file.Value.ContentType, file.Value.FileName);
    }

    [HttpPost("{id:guid}/rating")]
    [RequireAction(Actions.RatingsCreate)]
    public async Task<IActionResult> Rate(Guid id, CreateRatingRequest req, CancellationToken ct)
        => FromResult(await trust.RateAsync(User.UserId(), id, req, ct));
}

[ApiController]
[Route("api")]
public sealed class TrustController(RequestService requests, TrustService trust) : ApiControllerBase
{
    [HttpGet("notifications")]
    [RequireAction(Actions.NotificationsViewOwn)]
    public async Task<IActionResult> Notifications(CancellationToken ct)
        => Ok(await requests.ListNotificationsAsync(User.UserId(), ct));

    [HttpPost("notifications/read")]
    [RequireAction(Actions.NotificationsViewOwn)]
    public async Task<IActionResult> MarkRead(CancellationToken ct)
        => FromResult(await requests.MarkNotificationsReadAsync(User.UserId(), ct));

    [HttpPost("reports")]
    [RequireAction(Actions.ReportsCreate)]
    public async Task<IActionResult> Report(CreateReportRequest req, CancellationToken ct)
        => FromResult(await trust.ReportAsync(User.UserId(), req, ct));

    [HttpPost("blocks/{userId:guid}")]
    [RequireAction(Actions.BlocksManageOwn)]
    public async Task<IActionResult> Block(Guid userId, CancellationToken ct)
        => FromResult(await trust.BlockAsync(User.UserId(), userId, ct));

    [HttpDelete("blocks/{userId:guid}")]
    [RequireAction(Actions.BlocksManageOwn)]
    public async Task<IActionResult> Unblock(Guid userId, CancellationToken ct)
        => FromResult(await trust.UnblockAsync(User.UserId(), userId, ct));
}

/// <summary>Public landing data — visitors before registration, no auth.</summary>
[ApiController]
[Route("api/public")]
public sealed class PublicController(LandingService landing) : ApiControllerBase
{
    [HttpGet("landing")]
    public IActionResult Landing() => Ok(landing.Get());
}

[ApiController]
[Route("api/admin")]
public sealed class AdminController(AdminService admin) : ApiControllerBase
{
    [HttpGet("stats")]
    [RequireAction(Actions.AdminViewStats)]
    public IActionResult Stats() => Ok(admin.Stats());

    [HttpGet("reports")]
    [RequireAction(Actions.AdminViewReports)]
    public async Task<IActionResult> Reports([FromQuery] string? status, CancellationToken ct)
        => Ok(await admin.ListReportsAsync(status, ct));

    [HttpPost("reports/{id:guid}/resolve")]
    [RequireAction(Actions.AdminViewReports)]
    public async Task<IActionResult> Resolve(Guid id, ResolveReportRequest req, CancellationToken ct)
        => FromResult(await admin.ResolveReportAsync(id, req, ct));

    [HttpGet("users")]
    [RequireAction(Actions.AdminModerateUsers)]
    public IActionResult Users([FromQuery] string? query) => Ok(admin.ListUsers(query));

    [HttpPost("users/{id:guid}/suspend")]
    [RequireAction(Actions.AdminModerateUsers)]
    public async Task<IActionResult> Suspend(Guid id, CancellationToken ct)
        => FromResult(await admin.SetSuspendedAsync(id, true, ct));

    [HttpPost("users/{id:guid}/unsuspend")]
    [RequireAction(Actions.AdminModerateUsers)]
    public async Task<IActionResult> Unsuspend(Guid id, CancellationToken ct)
        => FromResult(await admin.SetSuspendedAsync(id, false, ct));

    [HttpPost("users/{id:guid}/hide")]
    [RequireAction(Actions.AdminHideContent)]
    public async Task<IActionResult> HideUser(Guid id, CancellationToken ct)
        => FromResult(await admin.SetHiddenAsync(id, true, ct));

    [HttpPost("users/{id:guid}/unhide")]
    [RequireAction(Actions.AdminHideContent)]
    public async Task<IActionResult> UnhideUser(Guid id, CancellationToken ct)
        => FromResult(await admin.SetHiddenAsync(id, false, ct));

    [HttpPost("requests/{id:guid}/hide")]
    [RequireAction(Actions.AdminHideContent)]
    public async Task<IActionResult> HideRequest(Guid id, CancellationToken ct)
        => FromResult(await admin.HideRequestAsync(id, ct));

    [HttpPost("ratings/{id:guid}/hide")]
    [RequireAction(Actions.AdminHideContent)]
    public async Task<IActionResult> HideRating(Guid id, CancellationToken ct)
        => FromResult(await admin.HideRatingAsync(id, ct));

    [HttpPost("skills")]
    [RequireAction(Actions.AdminManageSkills)]
    public async Task<IActionResult> CreateSkill(CreateSkillRequest req, CancellationToken ct)
        => FromResult(await admin.CreateSkillAsync(req, ct));

    [HttpGet("insights")]
    [RequireAction(Actions.AdminViewStats)]
    public IActionResult Insights() => Ok(admin.Insights());

    [HttpGet("review-queue")]
    [RequireAction(Actions.AdminModerateUsers)]
    public IActionResult ReviewQueue() => Ok(admin.ReviewQueue());

    [HttpPost("users/{id:guid}/approve")]
    [RequireAction(Actions.AdminModerateUsers)]
    public async Task<IActionResult> ApproveUser(Guid id, CancellationToken ct)
        => FromResult(await admin.ReviewUserAsync(id, true, ct));

    [HttpPost("users/{id:guid}/reject")]
    [RequireAction(Actions.AdminModerateUsers)]
    public async Task<IActionResult> RejectUser(Guid id, CancellationToken ct)
        => FromResult(await admin.ReviewUserAsync(id, false, ct));

    [HttpGet("abuse-flags")]
    [RequireAction(Actions.AdminViewReports)]
    public async Task<IActionResult> AbuseFlags(CancellationToken ct)
        => Ok(await admin.ListAbuseFlagsAsync(ct));

    [HttpPost("abuse-flags/{id:guid}/resolve")]
    [RequireAction(Actions.AdminViewReports)]
    public async Task<IActionResult> ResolveAbuseFlag(
        Guid id, ResolveAbuseFlagRequest req, CancellationToken ct)
        => FromResult(await admin.ResolveAbuseFlagAsync(id, req.Status ?? "", ct));

    [HttpGet("logs")]
    [RequireAction(Actions.AdminViewLogs)]
    public IActionResult Logs([FromQuery] string? level, [FromQuery] int take = 100)
        => Ok(admin.ListLogs(level, take));
}
