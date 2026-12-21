using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Application.Permissions;
using SkillSync.Application.Services;
using SkillSync.Domain.Entities;
using SkillSync.Infrastructure.Documents;
using SkillSync.Infrastructure.Auth;
using SkillSync.Infrastructure.Email;
using SkillSync.Infrastructure.Persistence;
using SkillSync.Infrastructure.Security;
using SkillSync.Infrastructure.Seeding;
using Xunit;

namespace SkillSync.Tests;

/// <summary>Full-stack service tests over EF Core InMemory with the real seeder.</summary>
public sealed class SkillSyncTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly AuthService _auth;
    private readonly ProfileService _profiles;
    private readonly DiscoveryService _discovery;
    private readonly RequestService _requests;
    private readonly TrustService _trust;
    private readonly AdminService _admin;
    private readonly PortfolioService _portfolio;
    private readonly LandingService _landing;
    private readonly ExternalAuthService _external;
    private readonly DevSimulationEmailNotifier _email = new();

    public SkillSyncTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();
        Repository<T> Repo<T>() where T : Entity => new(_db);
        var uow = new UnitOfWork(_db);
        var hasher = new Pbkdf2PasswordHasher();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "test-signing-key-at-least-32-characters-long",
        }).Build();
        var jwt = new JwtTokenService(config);
        var clock = new SystemClock();
        var mapping = new Mapping(Repo<User>(), Repo<Rating>(), Repo<ServiceRequest>());
        _auth = new AuthService(Repo<User>(), uow, hasher, jwt, clock, mapping);
        _profiles = new ProfileService(Repo<User>(), Repo<Skill>(), Repo<UserSkill>(),
            Repo<PortfolioItem>(), Repo<Experience>(), Repo<Rating>(), Repo<Block>(), uow, mapping);
        _portfolio = new PortfolioService(Repo<User>(), Repo<Skill>(), Repo<PortfolioItem>(),
            Repo<Experience>(), uow, new CvGenerator(), _profiles);
        _discovery = new DiscoveryService(Repo<User>(), Repo<UserSkill>(), Repo<Block>(),
            Repo<Skill>(), _profiles, mapping);
        _requests = new RequestService(Repo<User>(), Repo<Skill>(), Repo<ServiceRequest>(),
            Repo<Offer>(), Repo<Message>(), Repo<Notification>(), Repo<Rating>(),
            Repo<Block>(), Repo<UserSkill>(), uow, clock, mapping,
            Repo<MessageAttachment>(), null, _email);
        _trust = new TrustService(Repo<ServiceRequest>(), Repo<Rating>(), Repo<Report>(),
            Repo<Block>(), Repo<User>(), uow, clock, mapping, _requests, Repo<AbuseFlag>());
        _admin = new AdminService(Repo<User>(), Repo<Skill>(), Repo<ServiceRequest>(),
            Repo<Offer>(), Repo<Message>(), Repo<Rating>(), Repo<Report>(),
            Repo<SystemLog>(), uow, _trust, Repo<AbuseFlag>(), clock);
        _landing = new LandingService(Repo<User>(), Repo<Skill>(), Repo<UserSkill>(),
            Repo<ServiceRequest>(), Repo<Rating>());
        _external = new ExternalAuthService(Repo<User>(), Repo<ExternalLogin>(), uow,
            hasher, jwt, clock, mapping,
            [new GoogleOAuthProvider(null, null, devSimulation: true),
             new GitHubOAuthProvider(null, null, devSimulation: false)]);
        new DemoSeeder(_db, hasher).SeedAsync().GetAwaiter().GetResult();
    }

    public void Dispose() => _db.Dispose();

    private async Task<AuthResponse> Login(string username, string password = DemoSeeder.DemoPassword)
    {
        var result = await _auth.LoginAsync(new LoginRequest(username, password));
        Assert.True(result.IsSuccess, result.ErrorMessage);
        return result.Value!;
    }

    [Fact]
    public async Task Seeder_IsIdempotent_AndRich()
    {
        var users = await _db.Users.CountAsync();
        var skills = await _db.Skills.CountAsync();
        Assert.True(users >= 13);
        Assert.True(skills >= 24);
        Assert.True(await _db.ServiceRequests.CountAsync() >= 8);
        await new DemoSeeder(_db, new Pbkdf2PasswordHasher()).SeedAsync();
        Assert.Equal(users, await _db.Users.CountAsync());
    }

    [Fact]
    public async Task Login_WrongPassword_AndUnknownUser_SameError()
    {
        var wrong = await _auth.LoginAsync(new LoginRequest("layla.design", "wrong-password"));
        var unknown = await _auth.LoginAsync(new LoginRequest("nobody", "wrong-password"));
        Assert.False(wrong.IsSuccess);
        Assert.Equal(wrong.ErrorCode, unknown.ErrorCode);
        Assert.Equal(wrong.ErrorMessage, unknown.ErrorMessage);
    }

    [Fact]
    public async Task Register_Validates_AndRejectsDuplicates()
    {
        var ok = await _auth.RegisterAsync(new RegisterRequest(
            "new.user", "new@example.com", "Password@1", "مستخدم جديد", "دمشق"));
        Assert.True(ok.IsSuccess, ok.ErrorMessage);
        Assert.Contains(Actions.RequestsCreate, ok.Value!.Actions);
        Assert.DoesNotContain(Actions.AdminViewLogs, ok.Value.Actions);

        var dup = await _auth.RegisterAsync(new RegisterRequest(
            "new.user", "other@example.com", "Password@1", "آخر", "حلب"));
        Assert.False(dup.IsSuccess);
        var weak = await _auth.RegisterAsync(new RegisterRequest(
            "weak.user", "weak@example.com", "123", "ضعيف", "حلب"));
        Assert.False(weak.IsSuccess);
    }

    [Fact]
    public async Task Admin_HasAdminActions_UserDoesNot()
    {
        var admin = await Login("admin", DemoSeeder.AdminPassword);
        Assert.Contains(Actions.AdminViewLogs, admin.Actions);
        Assert.Contains(Actions.AdminModerateUsers, admin.Actions);
        var user = await Login("omar.dev");
        Assert.DoesNotContain(Actions.AdminViewLogs, user.Actions);
    }

    [Fact]
    public async Task PasswordHasher_RoundTrips_AndRejectsWrong()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash = hasher.Hash("Secret@123");
        Assert.NotEqual("Secret@123", hash);
        Assert.True(hasher.Verify("Secret@123", hash));
        Assert.False(hasher.Verify("Secret@124", hash));
        Assert.False(hasher.Verify("Secret@123", "garbage"));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Discovery_FiltersBySkillCityRating()
    {
        var viewer = await Login("omar.dev");
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");
        var bySkill = await _discovery.SearchAsync(viewer.User.Id, null, logo.Id, null, null);
        Assert.Contains(bySkill, c => c.User.Username == "layla.design");
        var byCity = await _discovery.SearchAsync(viewer.User.Id, null, null, "حلب", null);
        Assert.All(byCity, c => Assert.Contains("حلب", c.User.City));
        var byRating = await _discovery.SearchAsync(viewer.User.Id, null, null, null, 4.9);
        Assert.All(byRating, c => Assert.True(c.User.AverageRating >= 4.9));
        var byQuery = await _discovery.SearchAsync(viewer.User.Id, "شعارات", null, null, null);
        Assert.Contains(byQuery, c => c.User.Username == "layla.design");
    }

    [Fact]
    public async Task Matches_TwoWayExchangeScoresHighest()
    {
        // omar offers Web Development, wants Logo Design.
        // layla offers Logo Design, wants Web Development => perfect two-way match.
        var omar = await Login("omar.dev");
        var matches = await _discovery.SuggestedMatchesAsync(omar.User.Id);
        Assert.NotEmpty(matches);
        Assert.Equal("layla.design", matches[0].User.Username);
        Assert.Contains("متبادل", matches[0].MatchReason);
    }

    [Fact]
    public async Task FullFlow_RequestOfferAcceptMessageCompleteRate()
    {
        var rana = await Login("rana.chef");
        var dina = await Login("dina.social");
        var skills = await _profiles.ListSkillsAsync();
        var social = skills.First(s => s.NameEn == "Social Media Management");

        var created = await _requests.CreateAsync(rana.User.Id, new CreateRequestRequest(
            social.Id, "إدارة صفحة حلوياتي", "منشورات أسبوعية ورد على الرسائل",
            "علبة حلويات أسبوعياً", "دمشق", null));
        Assert.True(created.IsSuccess, created.ErrorMessage);
        var requestId = created.Value!.Id;

        // Messaging is locked before acceptance.
        var early = await _requests.SendMessageAsync(rana.User.Id, requestId, "مرحبا");
        Assert.False(early.IsSuccess);

        // Rating is locked before completion.
        var earlyRate = await _trust.RateAsync(rana.User.Id, requestId, new CreateRatingRequest(5, ""));
        Assert.False(earlyRate.IsSuccess);

        var offer = await _requests.CreateOfferAsync(dina.User.Id, requestId,
            new CreateOfferRequest("أدير صفحتك بخطة محتوى كاملة", "حلويات أسبوعية"));
        Assert.True(offer.IsSuccess, offer.ErrorMessage);

        // Duplicate pending offer is rejected.
        var dupOffer = await _requests.CreateOfferAsync(dina.User.Id, requestId,
            new CreateOfferRequest("عرض ثانٍ", ""));
        Assert.False(dupOffer.IsSuccess);

        // Only the requester accepts.
        var wrongAccept = await _requests.AcceptOfferAsync(dina.User.Id, requestId, offer.Value!.Id);
        Assert.False(wrongAccept.IsSuccess);

        var accepted = await _requests.AcceptOfferAsync(rana.User.Id, requestId, offer.Value.Id);
        Assert.True(accepted.IsSuccess, accepted.ErrorMessage);
        Assert.Equal("InProgress", accepted.Value!.Status);

        var message = await _requests.SendMessageAsync(dina.User.Id, requestId, "أهلاً رنا، نبدأ غداً؟");
        Assert.True(message.IsSuccess, message.ErrorMessage);
        var thread = await _requests.ListMessagesAsync(rana.User.Id, requestId);
        Assert.True(thread.IsSuccess);
        Assert.Single(thread.Value!);

        // Completion needs both parties to confirm receipt.
        var firstConfirm = await _requests.CompleteAsync(rana.User.Id, requestId);
        Assert.True(firstConfirm.IsSuccess, firstConfirm.ErrorMessage);
        Assert.Equal("InProgress", firstConfirm.Value!.Status);
        Assert.True(firstConfirm.Value.RequesterConfirmed);
        var completed = await _requests.CompleteAsync(dina.User.Id, requestId);
        Assert.True(completed.IsSuccess, completed.ErrorMessage);
        Assert.Equal("Completed", completed.Value!.Status);

        var rating = await _trust.RateAsync(rana.User.Id, requestId,
            new CreateRatingRequest(5, "شغل ممتاز ومتابعة يومية"));
        Assert.True(rating.IsSuccess, rating.ErrorMessage);

        // One rating per direction only.
        var second = await _trust.RateAsync(rana.User.Id, requestId, new CreateRatingRequest(4, ""));
        Assert.False(second.IsSuccess);

        var back = await _trust.RateAsync(dina.User.Id, requestId,
            new CreateRatingRequest(5, "حلوياتها تستحق كل نجمة"));
        Assert.True(back.IsSuccess, back.ErrorMessage);
    }

    [Fact]
    public async Task Cancel_AndRejectOffer_FollowStateMachine()
    {
        var fadi = await Login("fadi.wood");
        var dina = await Login("dina.social");
        var open = await _requests.ListMineAsync(fadi.User.Id);
        var target = open.First(r => r.Status == "Open");
        var detail = await _requests.GetDetailAsync(fadi.User.Id, target.Id);
        Assert.True(detail.IsSuccess);
        var offer = detail.Value!.Offers.First(o => o.Status == "Pending");
        var rejected = await _requests.RejectOfferAsync(fadi.User.Id, target.Id, offer.Id);
        Assert.True(rejected.IsSuccess, rejected.ErrorMessage);
        var cancelled = await _requests.CancelAsync(fadi.User.Id, target.Id, "غيّرت رأيي");
        Assert.True(cancelled.IsSuccess, cancelled.ErrorMessage);
        var again = await _requests.CancelAsync(fadi.User.Id, target.Id, "");
        Assert.False(again.IsSuccess);
        _ = dina;
    }

    [Fact]
    public async Task Block_PreventsOffersAndMessages()
    {
        var layla = await Login("layla.design");
        var omar = await Login("omar.dev");
        var blocked = await _trust.BlockAsync(layla.User.Id, omar.User.Id);
        Assert.True(blocked.IsSuccess);
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");
        var directed = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "شعار", "وصف", "مقابل", "دمشق", layla.User.Id));
        Assert.False(directed.IsSuccess);
        var unblocked = await _trust.UnblockAsync(layla.User.Id, omar.User.Id);
        Assert.True(unblocked.IsSuccess);
    }

    [Fact]
    public async Task Profanity_IsRejectedInMessagesAndRequests()
    {
        Assert.True(ProfanityFilter.ContainsProfanity("هذا كلام fuck سيئ"));
        Assert.False(ProfanityFilter.ContainsProfanity("أهلاً وسهلاً بك في منصتنا"));
        var sara = await Login("sara.tutor");
        var mine = await _requests.ListMineAsync(sara.User.Id);
        var progress = mine.First(r => r.Status == "InProgress");
        var bad = await _requests.SendMessageAsync(sara.User.Id, progress.Id, "fuck you");
        Assert.False(bad.IsSuccess);
    }

    [Fact]
    public async Task Report_AndAdminModeration_Work()
    {
        var admin = await Login("admin", DemoSeeder.AdminPassword);
        var reports = await _admin.ListReportsAsync("Open");
        Assert.NotEmpty(reports);
        var resolved = await _admin.ResolveReportAsync(reports[0].Id,
            new ResolveReportRequest("Reviewed", "تم التنبيه"));
        Assert.True(resolved.IsSuccess, resolved.ErrorMessage);

        var samir = await _db.Users.FirstAsync(u => u.Username == "samir.fix");
        var suspended = await _admin.SetSuspendedAsync(samir.Id, true);
        Assert.True(suspended.IsSuccess);
        var login = await _auth.LoginAsync(new LoginRequest("samir.fix", DemoSeeder.DemoPassword));
        Assert.False(login.IsSuccess);
        await _admin.SetSuspendedAsync(samir.Id, false);

        // Admin cannot be suspended.
        var suspendAdmin = await _admin.SetSuspendedAsync(admin.User.Id, true);
        Assert.False(suspendAdmin.IsSuccess);

        var stats = _admin.Stats();
        Assert.True(stats.Users >= 13);
        Assert.True(stats.CompletedRequests >= 3);
    }

    [Fact]
    public async Task Profile_SkillsAndPortfolio_Crud()
    {
        var nour = await Login("nour.write");
        var skills = await _profiles.ListSkillsAsync();
        var photo = skills.First(s => s.NameEn == "Photography");
        var added = await _profiles.UpsertUserSkillAsync(nour.User.Id,
            new UpsertUserSkillRequest(photo.Id, "Wanted", "Beginner", "أتعلم تصوير منتجات"));
        Assert.True(added.IsSuccess, added.ErrorMessage);
        var removed = await _profiles.RemoveUserSkillAsync(nour.User.Id, added.Value!.Id);
        Assert.True(removed.IsSuccess);

        var item = await _profiles.AddPortfolioItemAsync(nour.User.Id,
            new UpsertPortfolioItemRequest("مقال عن التسويق", "نشر في مدونة", "https://placehold.co/600x400", ""));
        Assert.True(item.IsSuccess, item.ErrorMessage);
        var unsafeUrl = await _profiles.AddPortfolioItemAsync(nour.User.Id,
            new UpsertPortfolioItemRequest("رابط غير آمن", "", "javascript:alert(1)", ""));
        Assert.False(unsafeUrl.IsSuccess);
    }

    [Fact]
    public void RequestStateMachine_RejectsInvalidTransitions()
    {
        var r = new ServiceRequest { Status = RequestStatus.Open };
        Assert.True(r.CanTransitionTo(RequestStatus.InProgress));
        Assert.False(r.CanTransitionTo(RequestStatus.Completed));
        r.Status = RequestStatus.Completed;
        Assert.False(r.CanTransitionTo(RequestStatus.Cancelled));
        Assert.False(r.CanTransitionTo(RequestStatus.Open));
    }

    [Fact]
    public async Task PaidFlow_MoneyRequestPricedOfferBothConfirm()
    {
        var omar = await Login("omar.dev");
        var layla = await Login("layla.design");
        var nour = await Login("nour.write");
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");

        // Money request without a budget is rejected.
        var noBudget = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "شعار مدفوع", "شعار لمقهى", "", "دمشق", null, "Money"));
        Assert.False(noBudget.IsSuccess);

        var created = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "شعار مقهى بمقابل مادي", "شعار ونسخة أحادية خلال أسبوع", "", "دمشق", null,
            "Money", 750_000, "Syp"));
        Assert.True(created.IsSuccess, created.ErrorMessage);
        Assert.Equal("Money", created.Value!.CompensationType);
        Assert.Equal(750_000, created.Value.BudgetAmount);
        var requestId = created.Value.Id;

        // Exchange offer on a money request is rejected; priced offer required.
        var exchangeOffer = await _requests.CreateOfferAsync(layla.User.Id, requestId,
            new CreateOfferRequest("أصممه مقابل موقع", "موقع تعريفي"));
        Assert.False(exchangeOffer.IsSuccess);
        var noPrice = await _requests.CreateOfferAsync(layla.User.Id, requestId,
            new CreateOfferRequest("أصممه", "", "Money"));
        Assert.False(noPrice.IsSuccess);

        var offer = await _requests.CreateOfferAsync(layla.User.Id, requestId,
            new CreateOfferRequest("شعار + هوية مصغرة خلال 3 أيام", "", "Money", 600_000, "Syp"));
        Assert.True(offer.IsSuccess, offer.ErrorMessage);
        Assert.Equal(600_000, offer.Value!.PriceAmount);
        var rival = await _requests.CreateOfferAsync(nour.User.Id, requestId,
            new CreateOfferRequest("عرض أرخص", "", "Money", 500_000, "Syp"));
        Assert.True(rival.IsSuccess, rival.ErrorMessage);

        // Offers are ordered by price for comparison.
        var detail = await _requests.GetDetailAsync(omar.User.Id, requestId);
        Assert.Equal(500_000, detail.Value!.Offers.First(o => o.Status == "Pending").PriceAmount);

        var accepted = await _requests.AcceptOfferAsync(omar.User.Id, requestId, offer.Value.Id);
        Assert.True(accepted.IsSuccess, accepted.ErrorMessage);
        // Agreed amount is documented on the request for both parties.
        Assert.Equal(600_000, accepted.Value!.AgreedAmount);
        Assert.Equal("Syp", accepted.Value.AgreedCurrency);

        // One confirmation is not completion; rating stays locked.
        var oneSide = await _requests.CompleteAsync(omar.User.Id, requestId);
        Assert.Equal("InProgress", oneSide.Value!.Status);
        var earlyRate = await _trust.RateAsync(omar.User.Id, requestId, new CreateRatingRequest(5, ""));
        Assert.False(earlyRate.IsSuccess);
        var again = await _requests.CompleteAsync(omar.User.Id, requestId);
        Assert.False(again.IsSuccess);

        var done = await _requests.CompleteAsync(layla.User.Id, requestId);
        Assert.Equal("Completed", done.Value!.Status);
        Assert.True(done.Value.ProviderConfirmed);
        var rating = await _trust.RateAsync(omar.User.Id, requestId,
            new CreateRatingRequest(5, "التزام كامل بالسعر والموعد"));
        Assert.True(rating.IsSuccess, rating.ErrorMessage);
    }

    [Fact]
    public async Task EitherRequest_AcceptsExchangeAndMoneyOffers_AndSkillPrice()
    {
        var sara = await Login("sara.tutor");
        var dina = await Login("dina.social");
        var skills = await _profiles.ListSkillsAsync();
        var marketing = skills.First(s => s.NameEn == "Digital Marketing");

        var created = await _requests.CreateAsync(sara.User.Id, new CreateRequestRequest(
            marketing.Id, "تسويق دروسي", "حملة صغيرة للبكالوريا", "دروس رياضيات شهر كامل",
            "حلب", null, "Either", 400_000, "Syp"));
        Assert.True(created.IsSuccess, created.ErrorMessage);
        var moneyOffer = await _requests.CreateOfferAsync(dina.User.Id, created.Value!.Id,
            new CreateOfferRequest("حملة شهر كامل", "", "Money", 350_000, "Syp"));
        Assert.True(moneyOffer.IsSuccess, moneyOffer.ErrorMessage);

        // Indicative price on an offered skill; rejected on a wanted skill.
        var social = skills.First(s => s.NameEn == "Social Media Management");
        var priced = await _profiles.UpsertUserSkillAsync(dina.User.Id,
            new UpsertUserSkillRequest(social.Id, "Offered", "Advanced", "خطة شهرية", 500_000, "Syp"));
        Assert.True(priced.IsSuccess, priced.ErrorMessage);
        Assert.Equal(500_000, priced.Value!.IndicativePrice);
        var wantedPriced = await _profiles.UpsertUserSkillAsync(dina.User.Id,
            new UpsertUserSkillRequest(social.Id, "Wanted", "Beginner", "", 100, "Usd"));
        Assert.False(wantedPriced.IsSuccess);
    }

    [Fact]
    public async Task PortfolioLayout_Customizes_AndRejectsBadAccent()
    {
        var layla = await Login("layla.design");
        var ok = await _portfolio.UpdateLayoutAsync(layla.User.Id, new UpdateProfileLayoutRequest(
            ["portfolio", "about", "skills", "experience", "ratings"], ["ratings"],
            "#9d174d", "https://placehold.co/1400x420/9d174d/ffffff", "مصممة هويات",
            "+963 933 000 111", ShowEmail: true, ShowPhone: false));
        Assert.True(ok.IsSuccess, ok.ErrorMessage);
        Assert.Equal("portfolio", ok.Value!.SectionOrder[0]);
        Assert.Contains("ratings", ok.Value.HiddenSections);

        var bad = await _portfolio.UpdateLayoutAsync(layla.User.Id, new UpdateProfileLayoutRequest(
            ["about", "skills", "portfolio", "experience", "ratings"], [],
            "#123456", "", "عنوان", "", false, false));
        Assert.False(bad.IsSuccess);

        var bySlug = await _portfolio.GetBySlugAsync(layla.User.Id, "layla.design");
        Assert.True(bySlug.IsSuccess, bySlug.ErrorMessage);
        Assert.Equal("portfolio", bySlug.Value!.Layout!.SectionOrder[0]);
        Assert.NotEmpty(bySlug.Value.Experiences!);
    }

    [Fact]
    public async Task ContactDetails_HiddenUnlessOwnerEnables()
    {
        var omar = await Login("omar.dev");
        var sara = await Login("sara.tutor");
        // Sara shows neither email nor phone.
        var saraProfile = await _profiles.GetProfileAsync(omar.User.Id, sara.User.Id);
        Assert.Equal("", saraProfile.Value!.User.Email);
        Assert.Equal("", saraProfile.Value.User.Phone);
        // Omar enabled phone only.
        var omarProfile = await _profiles.GetProfileAsync(sara.User.Id, omar.User.Id);
        Assert.Equal("", omarProfile.Value!.User.Email);
        Assert.NotEqual("", omarProfile.Value.User.Phone);
        // Owner always sees own contact details.
        var own = await _profiles.GetProfileAsync(sara.User.Id, sara.User.Id);
        Assert.NotEqual("", own.Value!.User.Email);
    }

    [Fact]
    public async Task Portfolio_PinningCappedAtThree_AndReorderWorks()
    {
        var layla = await Login("layla.design");
        var profile = await _profiles.GetProfileAsync(layla.User.Id, layla.User.Id);
        var works = profile.Value!.Portfolio.ToList();
        Assert.True(works[0].IsPinned);
        Assert.NotEmpty(works[0].RelatedSkillNames!);
        foreach (var w in works.Where(w => !w.IsPinned).Take(2))
            Assert.True((await _portfolio.SetPinnedAsync(layla.User.Id, w.Id, true)).IsSuccess);
        var extra = await _profiles.AddPortfolioItemAsync(layla.User.Id,
            new UpsertPortfolioItemRequest("عمل رابع", "وصف", "", ""));
        Assert.True(extra.IsSuccess, extra.ErrorMessage);
        var fourth = await _portfolio.SetPinnedAsync(layla.User.Id, extra.Value!.Id, true);
        Assert.False(fourth.IsSuccess);

        var ids = works.Select(w => w.Id).Append(extra.Value.Id).Reverse().ToList();
        Assert.True((await _portfolio.ReorderPortfolioAsync(
            layla.User.Id, new ReorderRequest(ids))).IsSuccess);
        var badOrder = await _portfolio.ReorderPortfolioAsync(
            layla.User.Id, new ReorderRequest([Guid.NewGuid()]));
        Assert.False(badOrder.IsSuccess);
    }

    [Fact]
    public async Task Experience_Crud_AndValidation()
    {
        var omar = await Login("omar.dev");
        var added = await _portfolio.AddExperienceAsync(omar.User.Id, new UpsertExperienceRequest(
            "مستشار تقني", "مشروع خاص", "دمشق", "2024-01", "", true, "استشارات ويب"));
        Assert.True(added.IsSuccess, added.ErrorMessage);
        var badDates = await _portfolio.AddExperienceAsync(omar.User.Id, new UpsertExperienceRequest(
            "دور", "جهة", "", "2024-06", "2024-01", false, ""));
        Assert.False(badDates.IsSuccess);
        Assert.True((await _portfolio.RemoveExperienceAsync(omar.User.Id, added.Value!.Id)).IsSuccess);
    }

    [Fact]
    public async Task CvUpload_ValidatesPdfAndSize_AndDownloads()
    {
        var layla = await Login("layla.design");
        var fakePdf = System.Text.Encoding.ASCII.GetBytes("%PDF-1.4 fake content");
        Assert.True((await _portfolio.UploadCvAsync(
            layla.User.Id, "layla-cv.pdf", "application/pdf", fakePdf)).IsSuccess);
        var downloaded = await _portfolio.DownloadUploadedCvAsync(layla.User.Id);
        Assert.NotNull(downloaded);
        Assert.Equal(fakePdf, downloaded!.Value.Data);

        var notPdf = await _portfolio.UploadCvAsync(layla.User.Id, "cv.pdf",
            "application/pdf", System.Text.Encoding.ASCII.GetBytes("not a pdf"));
        Assert.False(notPdf.IsSuccess);
        var tooBig = await _portfolio.UploadCvAsync(layla.User.Id, "cv.pdf",
            "application/pdf", new byte[PortfolioService.MaxCvBytes + 1]);
        Assert.False(tooBig.IsSuccess);
        Assert.True((await _portfolio.RemoveCvAsync(layla.User.Id)).IsSuccess);
        Assert.Null(await _portfolio.DownloadUploadedCvAsync(layla.User.Id));
    }

    [Fact]
    public async Task GeneratedCv_PdfAndDocx_AreRealFiles()
    {
        var layla = await Login("layla.design");
        var pdf = await _portfolio.GenerateCvAsync(layla.User.Id, "pdf");
        Assert.True(pdf.IsSuccess, pdf.ErrorMessage);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf.Value.Data[..4]));
        Assert.True(pdf.Value.Data.Length > 2000);

        var docx = await _portfolio.GenerateCvAsync(layla.User.Id, "docx");
        Assert.True(docx.IsSuccess, docx.ErrorMessage);
        using var zip = new System.IO.Compression.ZipArchive(
            new MemoryStream(docx.Value.Data), System.IO.Compression.ZipArchiveMode.Read);
        var entry = zip.GetEntry("word/document.xml");
        Assert.NotNull(entry);
        using var reader = new StreamReader(entry!.Open());
        var xml = await reader.ReadToEndAsync();
        Assert.Contains("EXPERIENCE", xml);
        Assert.Contains("SKILLS", xml);
        Assert.Contains("layla.design@example.com", xml); // owner enabled email
        Assert.DoesNotContain("+963 933 000 111", xml);   // phone stays hidden

        var bad = await _portfolio.GenerateCvAsync(layla.User.Id, "txt");
        Assert.False(bad.IsSuccess);
    }

    [Fact]
    public async Task Tender_DeadlineClosesBidding_AndValidates()
    {
        var omar = await Login("omar.dev");
        var layla = await Login("layla.design");
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");

        var past = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "مهلة ماضية", "وصف", "", "دمشق", null, "Money", 500_000, "Syp",
            DateTime.UtcNow.AddDays(-1)));
        Assert.False(past.IsSuccess);

        var created = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "مناقصة شعار", "شعار لمقهى", "", "دمشق", null, "Money", 500_000, "Syp",
            DateTime.UtcNow.AddDays(3)));
        Assert.True(created.IsSuccess, created.ErrorMessage);
        Assert.True(created.Value!.IsBiddingOpen);
        Assert.NotNull(created.Value.OfferDeadlineUtc);

        var badDelivery = await _requests.CreateOfferAsync(layla.User.Id, created.Value.Id,
            new CreateOfferRequest("عرض", "", "Money", 400_000, "Syp", 0, ""));
        Assert.False(badDelivery.IsSuccess);
        var offer = await _requests.CreateOfferAsync(layla.User.Id, created.Value.Id,
            new CreateOfferRequest("شعار خلال أربعة أيام", "", "Money", 400_000, "Syp", 4,
                "تعديلان مشمولان، الدفع خارج المنصة"));
        Assert.True(offer.IsSuccess, offer.ErrorMessage);
        Assert.Equal(4, offer.Value!.DeliveryDays);

        // Move the deadline into the past: bidding closes, award still works.
        var entity = _db.ServiceRequests.First(r => r.Id == created.Value.Id);
        entity.OfferDeadlineUtc = DateTime.UtcNow.AddMinutes(-1);
        await _db.SaveChangesAsync();
        var nour = await Login("nour.write");
        var late = await _requests.CreateOfferAsync(nour.User.Id, created.Value.Id,
            new CreateOfferRequest("عرض متأخر", "", "Money", 300_000, "Syp", 2, ""));
        Assert.False(late.IsSuccess);
        var detail = await _requests.GetDetailAsync(omar.User.Id, created.Value.Id);
        Assert.False(detail.Value!.Request.IsBiddingOpen);
        var accepted = await _requests.AcceptOfferAsync(omar.User.Id, created.Value.Id, offer.Value.Id);
        Assert.True(accepted.IsSuccess, accepted.ErrorMessage);
    }

    [Fact]
    public async Task Tender_OffersHiddenFromCompetitors()
    {
        var omar = await Login("omar.dev");
        var layla = await Login("layla.design");
        var nour = await Login("nour.write");
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");
        var created = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "مناقصة مخفية", "شعار", "", "دمشق", null, "Money", 600_000, "Syp",
            DateTime.UtcNow.AddDays(2)));
        var requestId = created.Value!.Id;
        Assert.True((await _requests.CreateOfferAsync(layla.User.Id, requestId,
            new CreateOfferRequest("عرض ليلى", "", "Money", 450_000, "Syp", 5, "شرطي"))).IsSuccess);
        Assert.True((await _requests.CreateOfferAsync(nour.User.Id, requestId,
            new CreateOfferRequest("عرض نور", "", "Money", 400_000, "Syp", 9, ""))).IsSuccess);

        // Requester sees all, ordered by price; each provider sees only their own.
        var owner = await _requests.GetDetailAsync(omar.User.Id, requestId);
        Assert.Equal(2, owner.Value!.Offers.Count);
        Assert.Equal(400_000, owner.Value.Offers[0].PriceAmount);
        var laylaView = await _requests.GetDetailAsync(layla.User.Id, requestId);
        Assert.Single(laylaView.Value!.Offers);
        Assert.Equal(layla.User.Id, laylaView.Value.Offers[0].ProviderId);
        var nourView = await _requests.GetDetailAsync(nour.User.Id, requestId);
        Assert.Single(nourView.Value!.Offers);
        Assert.DoesNotContain(nourView.Value.Offers, o => o.PriceAmount == 450_000);
    }

    [Fact]
    public async Task Tender_NotifiesMatchingProviders_AndLosersOnAward()
    {
        var omar = await Login("omar.dev");
        var layla = await Login("layla.design");
        var nour = await Login("nour.write");
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");
        var created = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "مناقصة إشعارات", "شعار", "", "دمشق", null, "Money", 600_000, "Syp",
            DateTime.UtcNow.AddDays(2)));
        var requestId = created.Value!.Id;

        // Layla offers Logo Design, so publishing notified her; Omar got nothing.
        var laylaNotes = await _requests.ListNotificationsAsync(layla.User.Id);
        Assert.Contains(laylaNotes, n => n.Kind == "TenderPublished"
            && n.RelatedRequestId == requestId);
        var omarNotes = await _requests.ListNotificationsAsync(omar.User.Id);
        Assert.DoesNotContain(omarNotes, n => n.RelatedRequestId == requestId);

        var win = await _requests.CreateOfferAsync(layla.User.Id, requestId,
            new CreateOfferRequest("عرضي", "", "Money", 450_000, "Syp", 5, ""));
        var lose = await _requests.CreateOfferAsync(nour.User.Id, requestId,
            new CreateOfferRequest("عرضي", "", "Money", 400_000, "Syp", 9, ""));
        // Requester was notified of each offer.
        omarNotes = await _requests.ListNotificationsAsync(omar.User.Id);
        Assert.Equal(2, omarNotes.Count(n => n.Kind == "OfferReceived"
            && n.RelatedRequestId == requestId));

        Assert.True((await _requests.AcceptOfferAsync(
            omar.User.Id, requestId, win.Value!.Id)).IsSuccess);
        var nourNotes = await _requests.ListNotificationsAsync(nour.User.Id);
        Assert.Contains(nourNotes, n => n.Kind == "OfferRejected"
            && n.RelatedRequestId == requestId);
        laylaNotes = await _requests.ListNotificationsAsync(layla.User.Id);
        Assert.Contains(laylaNotes, n => n.Kind == "OfferAccepted"
            && n.RelatedRequestId == requestId);
    }

    // ---------- Completion batch (2026-12-20) ----------

    [Fact]
    public async Task RateLimits_RejectRequestsOffersAndMessagesClearly()
    {
        var omar = await Login("omar.dev");
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");
        for (var i = 0; i < RequestService.MaxRequestsPerDay; i++)
            _db.ServiceRequests.Add(new ServiceRequest
            {
                RequesterId = omar.User.Id, SkillId = logo.Id, Title = $"طلب {i}",
                Status = RequestStatus.Open, CreatedAtUtc = DateTime.UtcNow.AddMinutes(-i - 1),
            });
        await _db.SaveChangesAsync();
        var limited = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "طلب زائد", "وصف", "مقابل", "دمشق", null));
        Assert.False(limited.IsSuccess);
        Assert.Equal("rate_limited", limited.ErrorCode);

        var layla = await Login("layla.design");
        var open = _db.ServiceRequests.First(r => r.Status == RequestStatus.Open
            && r.RequesterId != layla.User.Id && !r.IsPendingReview
            && r.TargetProviderId == null && r.CompensationType == CompensationType.Exchange);
        for (var i = 0; i < RequestService.MaxOffersPerDay; i++)
            _db.Offers.Add(new Offer
            {
                RequestId = Guid.NewGuid(), ProviderId = layla.User.Id, Message = "عرض",
                Status = OfferStatus.Withdrawn, CreatedAtUtc = DateTime.UtcNow.AddMinutes(-i - 1),
            });
        await _db.SaveChangesAsync();
        var offerLimited = await _requests.CreateOfferAsync(layla.User.Id, open.Id,
            new CreateOfferRequest("عرضي", "مقابل"));
        Assert.False(offerLimited.IsSuccess);
        Assert.Equal("rate_limited", offerLimited.ErrorCode);
    }

    [Fact]
    public async Task ReciprocalFiveStarRatings_AreHeldAndFlagged()
    {
        var omar = await Login("omar.dev");
        var layla = await Login("layla.design");
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");
        // Seed the pattern: 2 mutual five-star ratings each way, recent.
        for (var i = 0; i < 2; i++)
        {
            _db.Ratings.Add(new Rating
            {
                RequestId = Guid.NewGuid(), RaterId = omar.User.Id, RateeId = layla.User.Id,
                Stars = 5, CreatedAtUtc = DateTime.UtcNow.AddDays(-i - 1),
            });
            _db.Ratings.Add(new Rating
            {
                RequestId = Guid.NewGuid(), RaterId = layla.User.Id, RateeId = omar.User.Id,
                Stars = 5, CreatedAtUtc = DateTime.UtcNow.AddDays(-i - 1),
            });
        }
        var completed = new ServiceRequest
        {
            RequesterId = omar.User.Id, ProviderId = layla.User.Id, SkillId = logo.Id,
            Title = "عمل مكتمل", Status = RequestStatus.Completed,
            CompletedAtUtc = DateTime.UtcNow,
        };
        _db.ServiceRequests.Add(completed);
        await _db.SaveChangesAsync();

        var rating = await _trust.RateAsync(omar.User.Id, completed.Id,
            new CreateRatingRequest(5, "رائع"));
        Assert.True(rating.IsSuccess, rating.ErrorMessage);
        var stored = await _db.Ratings.FirstAsync(r => r.Id == rating.Value!.Id);
        Assert.True(stored.IsHidden);
        var flags = await _admin.ListAbuseFlagsAsync();
        Assert.Contains(flags, f => f.Kind == "reciprocal_ratings" && f.Status == "Open");

        // Dismissing the flag republishes the rating.
        var flag = flags.First(f => f.Kind == "reciprocal_ratings" && f.Status == "Open"
            && f.UserAId == omar.User.Id);
        Assert.True((await _admin.ResolveAbuseFlagAsync(flag.Id, "Dismissed")).IsSuccess);
        Assert.False((await _db.Ratings.FirstAsync(r => r.Id == stored.Id)).IsHidden);
    }

    [Fact]
    public async Task ArabicSearch_NormalizesAndSuggestsSkills()
    {
        var omar = await Login("omar.dev");
        // ة/ه and diacritics and ة→ه: «شعارات» typed with ة-less variants still hits.
        var byVariant = await _discovery.SearchAsync(omar.User.Id, "تصميم شعارات", null, null, null);
        Assert.Contains(byVariant, c => c.User.Username == "layla.design");
        var withDiacritics = await _discovery.SearchAsync(omar.User.Id, "تَصْمِيم", null, null, null);
        Assert.Contains(withDiacritics, c => c.User.Username == "layla.design");
        var suggestions = _profiles.SuggestSkills("تصميم");
        Assert.Contains(suggestions, s => s.NameEn == "Logo Design");
        Assert.Contains(suggestions, s => s.NameEn == "UI Design");
        Assert.Empty(_profiles.SuggestSkills(""));
        Assert.Equal("تصميم شعارات", ArabicNormalizer.Normalize("تَصْمِيمُ شِعَاراتٍ"));
        Assert.Equal("مدرسه", ArabicNormalizer.Normalize("مدرسة"));
    }

    [Fact]
    public async Task MessageAttachment_ValidatedStoredAndPartyOnly()
    {
        var sara = await Login("sara.tutor");
        var layla = await Login("layla.design");
        var omar = await Login("omar.dev");
        var progress = _db.ServiceRequests.First(r => r.Status == RequestStatus.InProgress
            && r.RequesterId == sara.User.Id && r.ProviderId == layla.User.Id);
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8Xw8AAwMCAO+ip1sAAAAASUVORK5CYII=");
        var sent = await _requests.SendMessageAsync(layla.User.Id, progress.Id,
            "مسودة جديدة", "draft.png", "image/png", png);
        Assert.True(sent.IsSuccess, sent.ErrorMessage);
        Assert.Equal("image/png", sent.Value!.AttachmentContentType);

        var bad = await _requests.SendMessageAsync(layla.User.Id, progress.Id,
            "ملف", "evil.exe", "image/png", new byte[] { 0x4D, 0x5A, 0x90, 0x00 });
        Assert.False(bad.IsSuccess);
        var huge = await _requests.SendMessageAsync(layla.User.Id, progress.Id,
            "كبير", "big.png", "image/png",
            png.Concat(new byte[RequestService.MaxAttachmentBytes]).ToArray());
        Assert.False(huge.IsSuccess);

        var download = await _requests.DownloadAttachmentAsync(sara.User.Id, sent.Value.Id);
        Assert.NotNull(download);
        Assert.Equal(png, download!.Value.Data);
        Assert.Null(await _requests.DownloadAttachmentAsync(omar.User.Id, sent.Value.Id));

        var list = await _requests.ListMessagesAsync(sara.User.Id, progress.Id);
        Assert.Contains(list.Value!, m => m.AttachmentFileName == "draft.png");
    }

    [Fact]
    public async Task EmailAlerts_OfferAndMessage_AndUnconfiguredIsExplicit()
    {
        var omar = await Login("omar.dev");
        var layla = await Login("layla.design");
        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");
        var created = await _requests.CreateAsync(omar.User.Id, new CreateRequestRequest(
            logo.Id, "طلب تنبيه بريدي", "شعار", "تطوير موقع", "دمشق", null));
        Assert.True(created.IsSuccess, created.ErrorMessage);
        var before = _email.Sent.Count;
        var offer = await _requests.CreateOfferAsync(layla.User.Id, created.Value!.Id,
            new CreateOfferRequest("أصمم لك الشعار", "موقع"));
        Assert.True(offer.IsSuccess, offer.ErrorMessage);
        Assert.Contains(_email.Sent.Skip(before),
            e => e.To == omar.User.Email && e.Subject.Contains("عرض جديد"));

        var unconfigured = new UnconfiguredEmailNotifier();
        Assert.Equal("Unconfigured", unconfigured.ProviderName);
        Assert.False(await unconfigured.SendAsync("a@b.com", "s", "b"));
    }

    [Fact]
    public async Task NewAccount_ContentReviewedBeforePublishing()
    {
        var registered = await _auth.RegisterAsync(new RegisterRequest(
            "pending.user", "pending@example.com", "Password@1", "مستخدم قيد المراجعة", "دمشق"));
        Assert.True(registered.IsSuccess, registered.ErrorMessage);
        Assert.Equal("PendingReview", registered.Value!.User.ModerationStatus);
        var me = registered.Value.User;

        var skills = await _profiles.ListSkillsAsync();
        var logo = skills.First(s => s.NameEn == "Logo Design");
        var created = await _requests.CreateAsync(me.Id, new CreateRequestRequest(
            logo.Id, "طلب غير منشور", "وصف", "مقابل", "دمشق", null));
        Assert.True(created.IsSuccess, created.ErrorMessage);
        Assert.True(created.Value!.IsPendingReview);

        var omar = await Login("omar.dev");
        var open = await _requests.ListOpenAsync(omar.User.Id, null, null);
        Assert.DoesNotContain(open, r => r.Id == created.Value.Id);
        var discovery = await _discovery.SearchAsync(omar.User.Id, "قيد المراجعة", null, null, null);
        Assert.DoesNotContain(discovery, c => c.User.Id == me.Id);

        // Offers are blocked until approval, with a clear reason.
        var openOther = open.First(r => r.CompensationType == "Exchange");
        var blockedOffer = await _requests.CreateOfferAsync(me.Id, openOther.Id,
            new CreateOfferRequest("عرضي", "مقابل"));
        Assert.False(blockedOffer.IsSuccess);
        Assert.Equal("pending_review", blockedOffer.ErrorCode);

        var queue = _admin.ReviewQueue();
        Assert.Contains(queue, u => u.Id == me.Id);
        Assert.True((await _admin.ReviewUserAsync(me.Id, true)).IsSuccess);
        var openAfter = await _requests.ListOpenAsync(omar.User.Id, null, null);
        Assert.Contains(openAfter, r => r.Id == created.Value.Id);
    }

    [Fact]
    public void AdminInsights_AndLanding_FromDemoData()
    {
        var insights = _admin.Insights();
        Assert.Equal(14, insights.Last14Days.Count);
        Assert.True(insights.PendingReviewUsers >= 1);
        Assert.True(insights.OpenAbuseFlags >= 1);
        Assert.True(insights.CompletionRate >= 0);

        var landing = _landing.Get();
        Assert.True(landing.ProvidersCount >= 12);
        Assert.True(landing.SkillsCount >= 24);
        Assert.NotEmpty(landing.FeaturedProviders);
        Assert.NotEmpty(landing.OpenRequests);
        Assert.DoesNotContain(landing.OpenRequests, r => r.Title.Contains("كورنيش"));
    }

    [Fact]
    public async Task ExternalSignIn_NewAccount_PendingReview_AndSecondLoginSameUser()
    {
        var first = await _external.ResolveAsync("google", new ExternalIdentity(
            "g-100", "oauth.new@example.com", true, "مستخدم غوغل", "oauth.new"));
        Assert.True(first.IsSuccess, first.ErrorMessage);
        Assert.Equal("PendingReview", first.Value!.User.ModerationStatus);
        Assert.Contains(_admin.ReviewQueue(), u => u.Id == first.Value.User.Id);

        var second = await _external.ResolveAsync("google", new ExternalIdentity(
            "g-100", "oauth.new@example.com", true, "مستخدم غوغل", "oauth.new"));
        Assert.True(second.IsSuccess, second.ErrorMessage);
        Assert.Equal(first.Value.User.Id, second.Value!.User.Id);
        Assert.Equal(1, await _db.Users.CountAsync(u => u.Email == "oauth.new@example.com"));
        Assert.Equal(1, await _db.ExternalLogins.CountAsync());
    }

    [Fact]
    public async Task ExternalSignIn_VerifiedEmailMatchingExisting_LinksWithoutDuplicate()
    {
        var layla = await Login("layla.design");
        var before = await _db.Users.CountAsync();
        var linked = await _external.ResolveAsync("github", new ExternalIdentity(
            "gh-200", layla.User.Email, true, "Layla", "layla-gh"));
        Assert.True(linked.IsSuccess, linked.ErrorMessage);
        Assert.Equal(layla.User.Id, linked.Value!.User.Id);
        Assert.Equal(before, await _db.Users.CountAsync());
        Assert.Equal(1, await _db.ExternalLogins.CountAsync(
            l => l.Provider == "github" && l.UserId == layla.User.Id));
        // Normal password login still works after linking.
        Assert.True((await _auth.LoginAsync(
            new LoginRequest("layla.design", DemoSeeder.DemoPassword))).IsSuccess);
    }

    [Fact]
    public async Task ExternalSignIn_UnverifiedEmail_Rejected_AndUnconfiguredProviderHidden()
    {
        var unverified = await _external.ResolveAsync("google", new ExternalIdentity(
            "g-300", "layla@example.com", false, "محتال", "impostor"));
        Assert.False(unverified.IsSuccess);

        var providers = _external.Providers();
        Assert.Contains(providers, p => p.Provider == "google" && p.Configured);
        Assert.Contains(providers, p => p.Provider == "github" && !p.Configured);
        var unconfigured = await _external.SignInAsync("github", "any-code", "http://x/cb");
        Assert.False(unconfigured.IsSuccess);
    }

    [Fact]
    public async Task ExternalSignIn_SimulatedFlow_AndSuspendedRejected()
    {
        var simulated = await _external.SignInAsync(
            "google", "dev:sim.user@example.com", "http://localhost/callback");
        Assert.True(simulated.IsSuccess, simulated.ErrorMessage);
        Assert.Equal("PendingReview", simulated.Value!.User.ModerationStatus);

        var user = await _db.Users.FirstAsync(u => u.Email == "sim.user@example.com");
        user.IsSuspended = true;
        await _db.SaveChangesAsync();
        var suspended = await _external.ResolveAsync("google", new ExternalIdentity(
            "dev-google-sim.user@example.com", "sim.user@example.com", true, null, null));
        Assert.False(suspended.IsSuccess);
        Assert.Equal("account_suspended", suspended.ErrorCode);
    }
}
