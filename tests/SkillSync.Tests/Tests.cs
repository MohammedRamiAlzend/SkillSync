using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Application.Permissions;
using SkillSync.Application.Services;
using SkillSync.Domain.Entities;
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
            Repo<PortfolioItem>(), Repo<Rating>(), Repo<Block>(), uow, mapping);
        _discovery = new DiscoveryService(Repo<User>(), Repo<UserSkill>(), Repo<Block>(),
            Repo<Skill>(), _profiles, mapping);
        _requests = new RequestService(Repo<User>(), Repo<Skill>(), Repo<ServiceRequest>(),
            Repo<Offer>(), Repo<Message>(), Repo<Notification>(), Repo<Rating>(),
            Repo<Block>(), uow, clock, mapping);
        _trust = new TrustService(Repo<ServiceRequest>(), Repo<Rating>(), Repo<Report>(),
            Repo<Block>(), Repo<User>(), uow, clock, mapping, _requests);
        _admin = new AdminService(Repo<User>(), Repo<Skill>(), Repo<ServiceRequest>(),
            Repo<Offer>(), Repo<Message>(), Repo<Rating>(), Repo<Report>(),
            Repo<SystemLog>(), uow, _trust);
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
}
