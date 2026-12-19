using Microsoft.AspNetCore.Mvc;
using SkillSync.Api.Middleware;
using SkillSync.Application.Dtos;
using SkillSync.Application.Permissions;
using SkillSync.Application.Services;

namespace SkillSync.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ApiControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest req, CancellationToken ct)
        => FromResult(await auth.RegisterAsync(req, ct));

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req, CancellationToken ct)
        => FromResult(await auth.LoginAsync(req, ct));

    [HttpGet("me")]
    [RequireAction(Actions.ProfileViewOwn)]
    public async Task<IActionResult> Me(CancellationToken ct)
        => FromResult(await auth.MeAsync(User.UserId(), ct));
}

[ApiController]
[Route("api")]
public sealed class ProfilesController(ProfileService profiles, DiscoveryService discovery) : ApiControllerBase
{
    [HttpGet("skills")]
    [RequireAction(Actions.DiscoverySearch)]
    public async Task<IActionResult> Skills(CancellationToken ct)
        => Ok(await profiles.ListSkillsAsync(ct));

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

    [HttpGet("logs")]
    [RequireAction(Actions.AdminViewLogs)]
    public IActionResult Logs([FromQuery] string? level, [FromQuery] int take = 100)
        => Ok(admin.ListLogs(level, take));
}
