namespace SkillSync.Application.Permissions;

/// <summary>
/// Named-action permissions. Every protected endpoint requires one action;
/// actions travel in the JWT as `act` claims. Roles are bundles of actions.
/// </summary>
public static class Actions
{
    public const string ProfileViewOwn = "profile.viewOwn";
    public const string ProfileEditOwn = "profile.editOwn";
    public const string SkillsManageOwn = "skills.manageOwn";
    public const string PortfolioManageOwn = "portfolio.manageOwn";
    public const string CvManageOwn = "cv.manageOwn";
    public const string DiscoverySearch = "discovery.search";
    public const string DiscoveryMatches = "discovery.matches";
    public const string RequestsCreate = "requests.create";
    public const string RequestsViewOwn = "requests.viewOwn";
    public const string RequestsCancelOwn = "requests.cancelOwn";
    public const string RequestsCompleteOwn = "requests.completeOwn";
    public const string OffersCreate = "offers.create";
    public const string OffersRespond = "offers.respond";
    public const string MessagesSend = "messages.send";
    public const string MessagesView = "messages.view";
    public const string NotificationsViewOwn = "notifications.viewOwn";
    public const string RatingsCreate = "ratings.create";
    public const string ReportsCreate = "reports.create";
    public const string BlocksManageOwn = "blocks.manageOwn";
    public const string AdminViewReports = "admin.viewReports";
    public const string AdminModerateUsers = "admin.moderateUsers";
    public const string AdminHideContent = "admin.hideContent";
    public const string AdminViewLogs = "admin.viewLogs";
    public const string AdminViewStats = "admin.viewStats";
    public const string AdminManageSkills = "admin.manageSkills";
}

public static class PermissionCatalog
{
    public static readonly IReadOnlyList<string> UserActions =
    [
        Actions.ProfileViewOwn, Actions.ProfileEditOwn, Actions.SkillsManageOwn,
        Actions.PortfolioManageOwn, Actions.CvManageOwn, Actions.DiscoverySearch, Actions.DiscoveryMatches,
        Actions.RequestsCreate, Actions.RequestsViewOwn, Actions.RequestsCancelOwn,
        Actions.RequestsCompleteOwn, Actions.OffersCreate, Actions.OffersRespond,
        Actions.MessagesSend, Actions.MessagesView, Actions.NotificationsViewOwn,
        Actions.RatingsCreate, Actions.ReportsCreate, Actions.BlocksManageOwn,
    ];

    public static readonly IReadOnlyList<string> AdminActions =
    [
        .. UserActions,
        Actions.AdminViewReports, Actions.AdminModerateUsers, Actions.AdminHideContent,
        Actions.AdminViewLogs, Actions.AdminViewStats, Actions.AdminManageSkills,
    ];

    public static IReadOnlyList<string> ForUser(bool isAdmin) => isAdmin ? AdminActions : UserActions;
}
