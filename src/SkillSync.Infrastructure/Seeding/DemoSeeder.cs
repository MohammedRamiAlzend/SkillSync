using Microsoft.EntityFrameworkCore;
using SkillSync.Application.Abstractions;
using SkillSync.Application.Services;
using SkillSync.Domain.Entities;
using SkillSync.Infrastructure.Persistence;

namespace SkillSync.Infrastructure.Seeding;

/// <summary>
/// Rich demo data so the platform can be explored immediately. Idempotent:
/// runs only when no users exist. Demo passwords are documented in the
/// README as trial-only and must never be used in production.
/// </summary>
public sealed class DemoSeeder(AppDbContext db, IPasswordHasher hasher)
{
    public const string DemoPassword = "SkillSync@2026";
    public const string AdminPassword = "Admin@2026";

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct)) return;
        var now = DateTime.UtcNow;

        var skillDefs = new (string Ar, string En, string Cat)[]
        {
            ("تصميم شعارات", "Logo Design", "تصميم"),
            ("تصميم واجهات", "UI Design", "تصميم"),
            ("مونتاج فيديو", "Video Editing", "تصميم"),
            ("تصوير فوتوغرافي", "Photography", "تصميم"),
            ("تطوير ويب", "Web Development", "تقنية"),
            ("تطوير تطبيقات", "Mobile Development", "تقنية"),
            ("برمجة بايثون", "Python Programming", "تقنية"),
            ("تحليل بيانات", "Data Analysis", "تقنية"),
            ("صيانة حواسيب", "Computer Repair", "تقنية"),
            ("ترجمة إنجليزية", "English Translation", "لغات"),
            ("تدريس رياضيات", "Math Tutoring", "تعليم"),
            ("تدريس فيزياء", "Physics Tutoring", "تعليم"),
            ("تعليم غيتار", "Guitar Lessons", "تعليم"),
            ("كتابة محتوى", "Content Writing", "كتابة"),
            ("كتابة سيرة ذاتية", "CV Writing", "كتابة"),
            ("تسويق إلكتروني", "Digital Marketing", "تسويق"),
            ("إدارة سوشيال ميديا", "Social Media Management", "تسويق"),
            ("محاسبة", "Accounting", "أعمال"),
            ("طبخ شرقي", "Oriental Cooking", "حياة"),
            ("حلويات", "Desserts & Baking", "حياة"),
            ("نجارة", "Carpentry", "حرف"),
            ("كهرباء منزلية", "Home Electrical", "حرف"),
            ("خياطة", "Sewing", "حرف"),
            ("تدريب لياقة", "Fitness Coaching", "حياة"),
        };
        var skills = skillDefs.Select(d => new Skill
        {
            NameAr = d.Ar, NameEn = d.En, Category = d.Cat, CreatedAtUtc = now.AddDays(-60),
        }).ToList();
        db.Skills.AddRange(skills);
        Skill S(string en) => skills.First(s => s.NameEn == en);

        var admin = new User
        {
            Username = "admin", Email = "admin@skillsync.local",
            PasswordHash = hasher.Hash(AdminPassword), DisplayName = "مدير المنصة",
            City = "دمشق", Bio = "حساب الإشراف على SkillSync", IsAdmin = true, PublicSlug = "admin",
            AvatarColor = "#7c3aed", CreatedAtUtc = now.AddDays(-60),
        };
        db.Users.Add(admin);

        var people = new (string User, string Name, string City, string Color, string Bio,
            (string Skill, SkillLevel Level, string Desc)[] Offered, string[] Wanted)[]
        {
            ("layla.design", "ليلى حسن", "دمشق", "#db2777", "مصممة شعارات وهويات بصرية منذ 6 سنوات، أحب البساطة والخط العربي.",
                [("Logo Design", SkillLevel.Expert, "شعار + هوية مصغرة خلال 3 أيام"), ("UI Design", SkillLevel.Advanced, "واجهات تطبيقات ومواقع")],
                ["Web Development", "English Translation"]),
            ("omar.dev", "عمر الشامي", "دمشق", "#0f766e", "مطور ويب full-stack، أبني مواقع سريعة ونظيفة.",
                [("Web Development", SkillLevel.Expert, "مواقع ومتاجر بـ React وASP.NET"), ("Python Programming", SkillLevel.Advanced, "أتمتة وسكربتات")],
                ["Logo Design", "Content Writing"]),
            ("sara.tutor", "سارة خليل", "حلب", "#2563eb", "مدرّسة رياضيات وفيزياء للثانوي، شرح مبسط وتمارين محلولة.",
                [("Math Tutoring", SkillLevel.Expert, "بكالوريا علمي — جلسات أونلاين"), ("Physics Tutoring", SkillLevel.Advanced, "ميكانيك وكهرباء")],
                ["UI Design", "Digital Marketing"]),
            ("karim.video", "كريم ناصر", "حمص", "#ea580c", "مونتير فيديو للسوشيال ميديا والإعلانات القصيرة.",
                [("Video Editing", SkillLevel.Expert, "ريلز وإعلانات 30–60 ثانية"), ("Photography", SkillLevel.Intermediate, "تصوير منتجات")],
                ["Accounting", "Fitness Coaching"]),
            ("nour.write", "نور الدين", "دمشق", "#0891b2", "كاتبة محتوى وسير ذاتية، أحوّل خبرتك إلى كلمات تبيع.",
                [("Content Writing", SkillLevel.Advanced, "مقالات ومنشورات"), ("CV Writing", SkillLevel.Expert, "سيرة ذاتية عربي/إنجليزي")],
                ["Logo Design", "Photography"]),
            ("hadi.data", "هادي منصور", "اللاذقية", "#4d7c0f", "محلل بيانات، لوحات متابعة وتقارير Excel وPower BI.",
                [("Data Analysis", SkillLevel.Advanced, "تقارير ولوحات مؤشرات"), ("Accounting", SkillLevel.Intermediate, "مسك دفاتر لمشاريع صغيرة")],
                ["Video Editing", "English Translation"]),
            ("rana.chef", "رنا عثمان", "دمشق", "#b45309", "طباخة منزلية، أكل شرقي وحلويات للمناسبات الصغيرة.",
                [("Oriental Cooking", SkillLevel.Expert, "عزائم حتى 20 شخصاً"), ("Desserts & Baking", SkillLevel.Advanced, "كنافة وبقلاوة وحلويات غربية")],
                ["Social Media Management", "Photography"]),
            ("fadi.wood", "فادي الحلبي", "حلب", "#92400e", "نجار أثاث حسب الطلب، إصلاح وتجديد قطع قديمة.",
                [("Carpentry", SkillLevel.Expert, "مكتبات وطاولات خشب طبيعي")],
                ["Digital Marketing", "Math Tutoring"]),
            ("maya.lang", "مايا سعد", "طرطوس", "#7c2d12", "مترجمة إنجليزية معتمدة، ترجمة وثائق ومحتوى تقني.",
                [("English Translation", SkillLevel.Expert, "ترجمة مع تدقيق لغوي")],
                ["Web Development", "Desserts & Baking"]),
            ("tarek.fit", "طارق زيدان", "دمشق", "#166534", "مدرب لياقة معتمد، برامج منزلية بدون معدات.",
                [("Fitness Coaching", SkillLevel.Advanced, "خطة 8 أسابيع + متابعة أسبوعية")],
                ["Video Editing", "Content Writing"]),
            ("dina.social", "دينا فارس", "حماة", "#be185d", "أدير حسابات سوشيال ميديا لمشاريع صغيرة وأبني خطط محتوى.",
                [("Social Media Management", SkillLevel.Advanced, "خطة شهرية + تصميم منشورات"), ("Digital Marketing", SkillLevel.Intermediate, "إعلانات ممولة بميزانية صغيرة")],
                ["Photography", "Accounting"]),
            ("samir.fix", "سمير عودة", "إدلب", "#334155", "فني صيانة حواسيب وكهرباء منزلية، خدمة سريعة وأمينة.",
                [("Computer Repair", SkillLevel.Advanced, "تشخيص وإصلاح وتجميع"), ("Home Electrical", SkillLevel.Intermediate, "تمديدات وإصلاح أعطال")],
                ["Guitar Lessons", "English Translation"]),
        };

        var users = new Dictionary<string, User>();
        foreach (var p in people)
        {
            var user = new User
            {
                Username = p.User, Email = $"{p.User}@example.com",
                PasswordHash = hasher.Hash(DemoPassword), DisplayName = p.Name,
                City = p.City, Bio = p.Bio, AvatarColor = p.Color, PublicSlug = p.User,
                CreatedAtUtc = now.AddDays(-45),
            };
            users[p.User] = user;
            db.Users.Add(user);
            foreach (var o in p.Offered)
            {
                var (price, currency) = IndicativePrice(o.Skill);
                db.UserSkills.Add(new UserSkill
                {
                    UserId = user.Id, SkillId = S(o.Skill).Id, Direction = SkillDirection.Offered,
                    Level = o.Level, Description = o.Desc, CreatedAtUtc = now.AddDays(-44),
                    IndicativePrice = price, PriceCurrency = currency,
                });
            }
            foreach (var w in p.Wanted)
                db.UserSkills.Add(new UserSkill
                {
                    UserId = user.Id, SkillId = S(w).Id, Direction = SkillDirection.Wanted,
                    Level = SkillLevel.Beginner, Description = "", CreatedAtUtc = now.AddDays(-44),
                });
        }

        static (decimal?, Currency?) IndicativePrice(string skill) => skill switch
        {
            "Logo Design" => (600_000, Currency.Syp),
            "UI Design" => (1_500_000, Currency.Syp),
            "Web Development" => (250, Currency.Usd),
            "Math Tutoring" => (150_000, Currency.Syp),
            "Video Editing" => (400_000, Currency.Syp),
            "Social Media Management" => (500_000, Currency.Syp),
            "English Translation" => (80, Currency.Usd),
            "Carpentry" => (2_000_000, Currency.Syp),
            _ => (null, null),
        };

        db.PortfolioItems.AddRange(
            new PortfolioItem { UserId = users["layla.design"].Id, Title = "هوية مقهى «حكاية»", Description = "شعار وخط عربي مخصص وألوان دافئة", ImageUrl = "https://placehold.co/800x500/db2777/ffffff?text=Cafe+Identity", LinkUrl = "" },
            new PortfolioItem { UserId = users["layla.design"].Id, Title = "شعار متجر عطور", Description = "علامة بسيطة قابلة للطباعة على العبوات", ImageUrl = "https://placehold.co/800x500/7c3aed/ffffff?text=Perfume+Logo", LinkUrl = "" },
            new PortfolioItem { UserId = users["omar.dev"].Id, Title = "متجر إلكتروني لمحل حلويات", Description = "طلبات واتساب ودفع عند الاستلام", ImageUrl = "https://placehold.co/800x500/0f766e/ffffff?text=E-Shop", LinkUrl = "" },
            new PortfolioItem { UserId = users["karim.video"].Id, Title = "إعلان مطعم 30 ثانية", Description = "تصوير ومونتاج وتلوين", ImageUrl = "https://placehold.co/800x500/ea580c/ffffff?text=Ad+Video", LinkUrl = "" },
            new PortfolioItem { UserId = users["rana.chef"].Id, Title = "سفرة عزيمة شامية", Description = "محاشي وكبة وحلويات لـ 15 شخصاً", ImageUrl = "https://placehold.co/800x500/b45309/ffffff?text=Shami+Table", LinkUrl = "" },
            new PortfolioItem { UserId = users["fadi.wood"].Id, Title = "مكتبة خشب جوز", Description = "تصميم وتنفيذ حسب مقاس الغرفة", ImageUrl = "https://placehold.co/800x500/92400e/ffffff?text=Walnut+Library", LinkUrl = "" });

        // Customized public profiles (2026-12-20): varied layout, accent,
        // cover, professional title, contact visibility and experience.
        void Customize(string username, string title, string accent, string cover,
            string order, string hidden, string phone, bool showEmail, bool showPhone)
        {
            var u = users[username];
            u.ProfessionalTitle = title; u.AccentColor = accent; u.CoverImageUrl = cover;
            u.SectionOrder = order; u.HiddenSections = hidden; u.Phone = phone;
            u.ShowEmail = showEmail; u.ShowPhone = showPhone;
        }
        Customize("layla.design", "مصممة هويات بصرية وخط عربي", "#9d174d",
            "https://placehold.co/1400x420/9d174d/ffffff?text=Layla+Design+Studio",
            "portfolio,about,skills,experience,ratings", "", "+963 933 000 111", true, false);
        Customize("omar.dev", "مطور ويب Full-Stack — React وASP.NET", "#1e3a5f",
            "https://placehold.co/1400x420/1e3a5f/ffffff?text=Omar+Dev",
            "about,experience,skills,portfolio,ratings", "", "+963 944 000 222", false, true);
        Customize("sara.tutor", "مدرّسة رياضيات وفيزياء للبكالوريا", "#173f35", "",
            "about,skills,experience,ratings,portfolio", "portfolio", "", false, false);
        Customize("karim.video", "مونتير فيديو ومصور منتجات", "#7c2d12",
            "https://placehold.co/1400x420/7c2d12/ffffff?text=Karim+Video",
            "portfolio,skills,about,ratings,experience", "experience", "", true, false);
        Customize("nour.write", "كاتبة محتوى وسير ذاتية ATS", "#a97a24", "",
            "about,portfolio,experience,skills,ratings", "", "+963 955 000 333", true, true);

        db.Experiences.AddRange(
            new Experience { UserId = users["layla.design"].Id, Title = "مصممة هويات بصرية", Organization = "عمل حر", Location = "دمشق", StartYearMonth = "2020-03", IsCurrent = true, Description = "هويات كاملة لمقاهي ومتاجر محلية: شعار، خط عربي، تغليف ومواد سوشيال ميديا.", SortOrder = 0 },
            new Experience { UserId = users["layla.design"].Id, Title = "مصممة جرافيك", Organization = "وكالة إعلان محلية", Location = "دمشق", StartYearMonth = "2018-06", EndYearMonth = "2020-02", Description = "منشورات وحملات مطبوعة ورقمية لعملاء تجزئة.", SortOrder = 1 },
            new Experience { UserId = users["omar.dev"].Id, Title = "مطور ويب Full-Stack", Organization = "عمل حر", Location = "دمشق (عن بعد)", StartYearMonth = "2021-01", IsCurrent = true, Description = "مواقع ومتاجر بـ React وASP.NET Core مع دفع عند الاستلام ولوحات إدارة عربية.", SortOrder = 0 },
            new Experience { UserId = users["omar.dev"].Id, Title = "مطور واجهات", Organization = "شركة برمجيات", Location = "دمشق", StartYearMonth = "2019-09", EndYearMonth = "2020-12", Description = "واجهات React لأنظمة إدارة داخلية.", SortOrder = 1 },
            new Experience { UserId = users["sara.tutor"].Id, Title = "مدرّسة رياضيات وفيزياء", Organization = "دروس خصوصية وأونلاين", Location = "حلب", StartYearMonth = "2017-09", IsCurrent = true, Description = "تحضير بكالوريا علمي بخطط متابعة وتمارين محلولة أسبوعياً.", SortOrder = 0 },
            new Experience { UserId = users["nour.write"].Id, Title = "كاتبة محتوى وسير ذاتية", Organization = "عمل حر", Location = "دمشق", StartYearMonth = "2022-02", IsCurrent = true, Description = "سير ذاتية عربي/إنجليزي متوافقة مع ATS ومقالات تسويقية.", SortOrder = 0 });

        // Pinned works with related skills lead Layla's and Omar's profiles.
        var laylaWorks = db.PortfolioItems.Local.Where(p => p.UserId == users["layla.design"].Id).ToList();
        if (laylaWorks.Count >= 2)
        {
            laylaWorks[0].IsPinned = true; laylaWorks[0].SortOrder = 0;
            laylaWorks[0].RelatedSkillIds = $"{S("Logo Design").Id},{S("UI Design").Id}";
            laylaWorks[0].LinkUrl = "https://example.com/layla/cafe-identity";
            laylaWorks[1].SortOrder = 1;
            laylaWorks[1].RelatedSkillIds = S("Logo Design").Id.ToString();
        }
        var omarWork = db.PortfolioItems.Local.FirstOrDefault(p => p.UserId == users["omar.dev"].Id);
        if (omarWork is not null)
        {
            omarWork.IsPinned = true;
            omarWork.RelatedSkillIds = $"{S("Web Development").Id},{S("Python Programming").Id}";
            omarWork.LinkUrl = "https://example.com/omar/eshop";
        }
        db.PortfolioItems.AddRange(
            new PortfolioItem { UserId = users["layla.design"].Id, Title = "هوية مطعم شرقي", Description = "شعار وقائمة طعام وتغليف توصيل", ImageUrl = "https://placehold.co/800x500/a97a24/ffffff?text=Restaurant+Brand", LinkUrl = "", SortOrder = 2, RelatedSkillIds = S("Logo Design").Id.ToString() },
            new PortfolioItem { UserId = users["nour.write"].Id, Title = "سيرة ذاتية لمهندس برمجيات", Description = "نسختان عربي وإنجليزي بقالب ATS", ImageUrl = "https://placehold.co/800x500/0891b2/ffffff?text=ATS+CV", LinkUrl = "", IsPinned = true, SortOrder = 0, RelatedSkillIds = S("CV Writing").Id.ToString() },
            new PortfolioItem { UserId = users["karim.video"].Id, Title = "تصوير منتجات عطور", Description = "20 منتجاً بخلفية بيضاء لمتجر إلكتروني", ImageUrl = "https://placehold.co/800x500/ea580c/ffffff?text=Product+Shoot", LinkUrl = "", IsPinned = true, SortOrder = 0, RelatedSkillIds = $"{S("Photography").Id},{S("Video Editing").Id}" });

        ServiceRequest Req(string requester, string skill, string title, string desc, string exchange,
            string city, RequestStatus status, int daysAgo, string? provider = null, string? target = null,
            CompensationType compensation = CompensationType.Exchange,
            decimal? budget = null, Currency? budgetCurrency = null,
            decimal? agreed = null, Currency? agreedCurrency = null, string agreedExchange = "")
        {
            var r = new ServiceRequest
            {
                RequesterId = users[requester].Id, SkillId = S(skill).Id, Title = title,
                Description = desc, ExchangeOffer = exchange, City = city, Status = status,
                ProviderId = provider is null ? null : users[provider].Id,
                TargetProviderId = target is null ? null : users[target].Id,
                CompensationType = compensation, BudgetAmount = budget, BudgetCurrency = budgetCurrency,
                AgreedAmount = agreed, AgreedCurrency = agreedCurrency,
                AgreedExchangeTerms = agreedExchange,
                CreatedAtUtc = now.AddDays(-daysAgo),
                CompletedAtUtc = status == RequestStatus.Completed ? now.AddDays(-daysAgo + 4) : null,
                RequesterConfirmedAtUtc = status == RequestStatus.Completed ? now.AddDays(-daysAgo + 4) : null,
                ProviderConfirmedAtUtc = status == RequestStatus.Completed ? now.AddDays(-daysAgo + 4) : null,
            };
            db.ServiceRequests.Add(r);
            return r;
        }

        // Completed exchanges with two-way ratings.
        var done1 = Req("omar.dev", "Logo Design", "شعار لمشروعي البرمجي", "أحتاج شعاراً بسيطاً لتطبيق إدارة مهام، ألوان هادئة ونسخة أحادية للطباعة.",
            "أبني لك صفحة هبوط لمعرض أعمالك", "دمشق", RequestStatus.Completed, 20, "layla.design");
        var done2 = Req("layla.design", "English Translation", "ترجمة صفحة معرض أعمالي", "ترجمة 6 مشاريع من العربي للإنجليزي بأسلوب تسويقي.",
            "تصميم 3 منشورات سوشيال ميديا", "دمشق", RequestStatus.Completed, 15, "maya.lang");
        var done3 = Req("dina.social", "Photography", "تصوير منتجات لمتجر عطور", "20 منتجاً بخلفية بيضاء وإضاءة نظيفة للانستغرام.",
            "خطة محتوى شهر كامل لحسابك", "حماة", RequestStatus.Completed, 12, "karim.video");

        // In-progress with messages.
        var progress = Req("sara.tutor", "UI Design", "واجهة منصة دروسي", "أريد واجهة بسيطة لعرض دروسي وحجز الجلسات، عربي RTL.",
            "دروس رياضيات لأولادك فصلاً كاملاً", "حلب", RequestStatus.InProgress, 3, "layla.design");
        var progressOffer = new Offer
        {
            RequestId = progress.Id, ProviderId = users["layla.design"].Id,
            Message = "أصمم لك 5 شاشات رئيسية مع نسخة موبايل، ونراجع معاً خطوة بخطوة.",
            ExchangeTerms = "دروس رياضيات لبنتي مرتين أسبوعياً", Status = OfferStatus.Accepted,
            CreatedAtUtc = now.AddDays(-2),
        };
        db.Offers.Add(progressOffer);
        progress.AcceptedOfferId = progressOffer.Id;
        progress.AgreedExchangeTerms = progressOffer.ExchangeTerms;
        db.Messages.AddRange(
            new Message { RequestId = progress.Id, SenderId = users["layla.design"].Id, Body = "أهلاً سارة، شفت طلبك ومتحمسة نشتغل سوا. عندك ألوان مفضلة للمنصة؟", CreatedAtUtc = now.AddDays(-2).AddHours(1) },
            new Message { RequestId = progress.Id, SenderId = users["sara.tutor"].Id, Body = "أهلاً ليلى! بحب الأزرق الهادئ مع أبيض. وبنتي جاهزة نبدأ دروسها من الأسبوع الجاية.", CreatedAtUtc = now.AddDays(-2).AddHours(2) },
            new Message { RequestId = progress.Id, SenderId = users["layla.design"].Id, Body = "ممتاز، ببعتلك أول مسودة بكرا المسا إن شاء الله.", CreatedAtUtc = now.AddDays(-1) });

        // Open requests collecting offers.
        var open1 = Req("rana.chef", "Social Media Management", "إدارة صفحة مطبخي المنزلي", "أحتاج من يدير صفحة الانستغرام: منشورات أسبوعية ورد على الرسائل.",
            "عزيمة كاملة لعائلتك أو حلويات أسبوعية", "دمشق", RequestStatus.Open, 2);
        var open2 = Req("fadi.wood", "Digital Marketing", "تسويق ورشة النجارة", "ورشتي بحلب وأريد زبائن جدد عبر فيسبوك وانستغرام بميزانية صغيرة.",
            "طاولة قهوة خشب طبيعي حسب طلبك", "حلب", RequestStatus.Open, 1);
        var open3 = Req("samir.fix", "Guitar Lessons", "دروس غيتار للمبتدئين", "عندي غيتار من سنتين وبدي أتعلم الأساسيات، دروس أونلاين مساءً.",
            "صيانة حاسوبك وترقيته", "إدلب", RequestStatus.Open, 4);
        var open4 = Req("tarek.fit", "Video Editing", "مونتاج فيديوهات تمارين", "10 فيديوهات قصيرة لانستغرام مع ترجمة عربية على الشاشة.",
            "برنامج لياقة شخصي 8 أسابيع", "دمشق", RequestStatus.Open, 1, target: "karim.video");

        open1.OfferDeadlineUtc = now.AddDays(3);
        open2.OfferDeadlineUtc = now.AddDays(5);
        open3.OfferDeadlineUtc = now.AddDays(-1); // bidding already closed
        open4.OfferDeadlineUtc = now.AddDays(2);
        db.Offers.AddRange(
            new Offer { RequestId = open1.Id, ProviderId = users["dina.social"].Id, Message = "أدير صفحتك بخطة محتوى شهرية وتصميم منشورات، وعندي خبرة مع مطابخ منزلية.", ExchangeTerms = "حلويات أسبوعية تكفيني تماماً", DeliveryDays = 3, Terms = "منشور يومياً ورد على الرسائل مساءً، تقرير أسبوعي", Status = OfferStatus.Pending, CreatedAtUtc = now.AddDays(-1) },
            new Offer { RequestId = open2.Id, ProviderId = users["dina.social"].Id, Message = "أبني لك حملة محلية بحلب تستهدف أصحاب البيوت الجديدة.", ExchangeTerms = "طاولة القهوة حلمي من زمان", DeliveryDays = 14, Terms = "حملة تجريبية أولى ثم تقييم النتائج معاً", Status = OfferStatus.Pending, CreatedAtUtc = now.AddHours(-20) },
            new Offer { RequestId = done1.Id, ProviderId = users["layla.design"].Id, Message = "أصمم الشعار مع 3 مقترحات أولية.", ExchangeTerms = "صفحة هبوط لمعرضي", Status = OfferStatus.Accepted, CreatedAtUtc = now.AddDays(-19) });

        void Rate(ServiceRequest r, string rater, string ratee, int stars, string comment, int daysAgo)
            => db.Ratings.Add(new Rating
            {
                RequestId = r.Id, RaterId = users[rater].Id, RateeId = users[ratee].Id,
                Stars = stars, Comment = comment, CreatedAtUtc = now.AddDays(-daysAgo),
            });
        Rate(done1, "omar.dev", "layla.design", 5, "شغل نظيف وتسليم قبل الموعد، الشعار طلع أحلى مما تخيلت.", 16);
        Rate(done1, "layla.design", "omar.dev", 5, "صفحة الهبوط سريعة وجميلة، تعامل راقٍ وواضح من البداية.", 16);
        Rate(done2, "layla.design", "maya.lang", 5, "ترجمة دقيقة وبأسلوب تسويقي ممتاز.", 11);
        Rate(done2, "maya.lang", "layla.design", 4, "منشورات جميلة، تأخر بسيط بيوم واحد فقط.", 11);
        Rate(done3, "dina.social", "karim.video", 5, "صور احترافية رفعت مبيعات المتجر فعلاً.", 8);
        Rate(done3, "karim.video", "dina.social", 5, "خطة محتوى مدروسة ومتابعة يومية.", 8);

        // Paid work: money agreed and documented, paid outside the platform.
        var paidDone = Req("hadi.data", "Logo Design", "شعار شركة تحليل بيانات",
            "شعار احترافي مع دليل ألوان وخطوط، تسليم خلال أسبوع.", "", "اللاذقية",
            RequestStatus.Completed, 18, "layla.design", null,
            CompensationType.Money, 800_000, Currency.Syp, 650_000, Currency.Syp);
        var paidOffer = new Offer
        {
            RequestId = paidDone.Id, ProviderId = users["layla.design"].Id,
            Message = "شعار + دليل هوية مصغر، دفعة عند البدء والباقي عند التسليم.",
            CompensationType = CompensationType.Money, PriceAmount = 650_000,
            PriceCurrency = Currency.Syp, Status = OfferStatus.Accepted,
            CreatedAtUtc = now.AddDays(-17),
        };
        db.Offers.Add(paidOffer);
        paidDone.AcceptedOfferId = paidOffer.Id;
        Rate(paidDone, "hadi.data", "layla.design", 5, "سعر واضح من البداية وتسليم ملتزم، أنصح بها.", 14);
        Rate(paidDone, "layla.design", "hadi.data", 5, "دفع متفق عليه خارج المنصة بلا أي تأخير.", 14);

        var paidProgress = Req("maya.lang", "Web Development", "موقع شخصي للمترجمة",
            "موقع تعريفي من 4 صفحات مع نموذج طلب ترجمة، عربي وإنجليزي.", "", "طرطوس",
            RequestStatus.InProgress, 2, "omar.dev", null,
            CompensationType.Money, 300, Currency.Usd, 250, Currency.Usd);
        var paidProgressOffer = new Offer
        {
            RequestId = paidProgress.Id, ProviderId = users["omar.dev"].Id,
            Message = "موقع سريع بـ React مع لوحة بسيطة لتعديل النصوص.",
            CompensationType = CompensationType.Money, PriceAmount = 250,
            PriceCurrency = Currency.Usd, Status = OfferStatus.Accepted,
            CreatedAtUtc = now.AddDays(-1),
        };
        db.Offers.Add(paidProgressOffer);
        paidProgress.AcceptedOfferId = paidProgressOffer.Id;
        db.Messages.AddRange(
            new Message { RequestId = paidProgress.Id, SenderId = users["omar.dev"].Id, Body = "أهلاً مايا، المبلغ المتفق عليه 250 دولار موثق بالطلب، والدفع بيننا خارج المنصة كما اتفقنا: نصف عند البدء ونصف عند التسليم.", CreatedAtUtc = now.AddDays(-1).AddHours(2) },
            new Message { RequestId = paidProgress.Id, SenderId = users["maya.lang"].Id, Body = "تمام عمر، حوّلت النصف الأول. بانتظار أول نسخة.", CreatedAtUtc = now.AddDays(-1).AddHours(3) });

        var openPaid = Req("karim.video", "Accounting", "محاسبة شهرية لاستوديو مونتاج",
            "مسك دفاتر ورواتب فريق صغير وتقرير شهري، عمل عن بعد.", "", "حمص",
            RequestStatus.Open, 1, null, null, CompensationType.Money, 900_000, Currency.Syp);
        var openEither = Req("nour.write", "Photography", "صور شخصية احترافية",
            "جلسة تصوير ساعة واحدة لصور الملف المهني والسيرة الذاتية.",
            "كتابة سيرتك الذاتية ومقال تعريفي", "دمشق",
            RequestStatus.Open, 2, null, null, CompensationType.Either, 350_000, Currency.Syp);
        openPaid.OfferDeadlineUtc = now.AddDays(4);
        openEither.OfferDeadlineUtc = now.AddDays(6);
        db.Offers.AddRange(
            new Offer { RequestId = openPaid.Id, ProviderId = users["hadi.data"].Id, Message = "محاسبة كاملة مع تقرير شهري ولوحة مؤشرات.", CompensationType = CompensationType.Money, PriceAmount = 750_000, PriceCurrency = Currency.Syp, DeliveryDays = 30, Terms = "دفع شهري خارج المنصة، تقرير قبل يوم 5 من كل شهر", Status = OfferStatus.Pending, CreatedAtUtc = now.AddHours(-10) },
            new Offer { RequestId = openEither.Id, ProviderId = users["karim.video"].Id, Message = "جلسة تصوير مع تعديل 10 صور مختارة.", CompensationType = CompensationType.Money, PriceAmount = 300_000, PriceCurrency = Currency.Syp, DeliveryDays = 2, Terms = "تسليم الصور المعدلة خلال يومين، إعادة جلسة إن لم تعجبك", Status = OfferStatus.Pending, CreatedAtUtc = now.AddDays(-1) });

        db.Notifications.AddRange(
            new Notification { UserId = users["rana.chef"].Id, Kind = NotificationKind.OfferReceived, Title = "عرض جديد على طلبك", Body = open1.Title, RelatedRequestId = open1.Id, CreatedAtUtc = now.AddDays(-1) },
            new Notification { UserId = users["karim.video"].Id, Kind = NotificationKind.System, Title = "طلب خدمة جديد موجّه إليك", Body = open4.Title, RelatedRequestId = open4.Id, CreatedAtUtc = now.AddDays(-1) },
            new Notification { UserId = users["hadi.data"].Id, Kind = NotificationKind.TenderPublished, Title = "طلب جديد بمهارتك — قدّم عرضك", Body = openPaid.Title, RelatedRequestId = openPaid.Id, CreatedAtUtc = now.AddDays(-1) },
            new Notification { UserId = users["sara.tutor"].Id, Kind = NotificationKind.Message, Title = "رسالة جديدة", Body = progress.Title, RelatedRequestId = progress.Id, CreatedAtUtc = now.AddDays(-1) });

        db.Reports.Add(new Report
        {
            ReporterId = users["hadi.data"].Id, ReportedUserId = users["samir.fix"].Id,
            Reason = "تأخر عن موعد متفق عليه مرتين دون اعتذار (بلاغ تجريبي لعرض لوحة الإشراف).",
            Status = ReportStatus.Open, CreatedAtUtc = now.AddHours(-6),
        });

        // ---- Completion batch demo data (2026-12-20) ----
        // Normalized Arabic search text for skills and profiles.
        foreach (var skill in skills)
            skill.SearchText = ArabicNormalizer.Normalize(
                $"{skill.NameAr} {skill.NameEn} {skill.Category}");
        foreach (var user in users.Values.Append(admin))
            user.SearchText = ArabicNormalizer.Normalize(
                $"{user.DisplayName} {user.City} {user.ProfessionalTitle} {user.Bio} {user.Username}");

        // A new account awaiting content review, with an unpublished request.
        var pendingUser = new User
        {
            Username = "fadi.new", Email = "fadi.new@example.com",
            PasswordHash = hasher.Hash(DemoPassword), DisplayName = "فادي جديد",
            City = "اللاذقية", Bio = "حساب جديد بانتظار مراجعة الإدارة قبل النشر.",
            AvatarColor = "#a97a24", PublicSlug = "fadi.new",
            ModerationStatus = ModerationStatus.PendingReview,
            CreatedAtUtc = now.AddHours(-5),
        };
        pendingUser.SearchText = ArabicNormalizer.Normalize(
            $"{pendingUser.DisplayName} {pendingUser.City} {pendingUser.Bio}");
        db.Users.Add(pendingUser);
        db.ServiceRequests.Add(new ServiceRequest
        {
            RequesterId = pendingUser.Id, SkillId = S("Logo Design").Id,
            Title = "شعار لمقهى جديد على الكورنيش",
            Description = "طلب من حساب جديد — لا يظهر للعامة قبل اعتماد الحساب.",
            ExchangeOffer = "قهوة مجانية لمدة شهر", City = "اللاذقية",
            Status = RequestStatus.Open, IsPendingReview = true,
            CreatedAtUtc = now.AddHours(-4),
        });

        // A message with an image attachment (1x1 PNG) in the live conversation.
        var attachmentMessage = new Message
        {
            RequestId = progress.Id, SenderId = users["layla.design"].Id,
            Body = "هي أول مسودة للشعار، شو رأيك بالألوان؟",
            CreatedAtUtc = now.AddHours(-3),
        };
        db.Messages.Add(attachmentMessage);
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8Xw8AAwMCAO+ip1sAAAAASUVORK5CYII=");
        db.MessageAttachments.Add(new MessageAttachment
        {
            MessageId = attachmentMessage.Id, FileName = "logo-draft.png",
            ContentType = "image/png", SizeBytes = png.Length, Data = png,
            CreatedAtUtc = now.AddHours(-3),
        });

        // A flagged reciprocal-rating pattern for the admin queue.
        db.AbuseFlags.Add(new AbuseFlag
        {
            Kind = "reciprocal_ratings",
            UserAId = users["samir.fix"].Id, UserBId = users["hadi.data"].Id,
            Detail = "نمط تجريبي: تقييمات خمس نجوم متبادلة متكررة خلال 30 يوماً — بانتظار مراجعة الإدارة",
            Status = AbuseFlagStatus.Open, CreatedAtUtc = now.AddHours(-2),
        });

        await db.SaveChangesAsync(ct);
    }
}
