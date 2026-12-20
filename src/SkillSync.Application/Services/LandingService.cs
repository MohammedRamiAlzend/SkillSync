using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

/// <summary>Public landing data for visitors before registration (2026-12-20):
/// real counts and examples from approved, visible content only — no contact
/// details, no internal ids.</summary>
public sealed class LandingService(
    IRepository<User> users,
    IRepository<Skill> skills,
    IRepository<UserSkill> userSkills,
    IRepository<ServiceRequest> requests,
    IRepository<Rating> ratings)
{
    public LandingDto Get()
    {
        var providers = users.Query()
            .Where(u => !u.IsAdmin && !u.IsHidden && !u.IsSuspended
                && u.ModerationStatus == ModerationStatus.Approved).ToList();
        var skillMap = skills.Query().ToDictionary(s => s.Id);
        var featured = providers
            .Select(u =>
            {
                var mine = ratings.Query().Where(r => r.RateeId == u.Id && !r.IsHidden).ToList();
                var offered = userSkills.Query()
                    .Where(us => us.UserId == u.Id && us.Direction == SkillDirection.Offered)
                    .ToList()
                    .Where(us => skillMap.ContainsKey(us.SkillId))
                    .Select(us => skillMap[us.SkillId].NameAr).Take(3).ToList();
                return new LandingProviderDto(u.DisplayName, u.City, u.ProfessionalTitle,
                    mine.Count == 0 ? 0 : Math.Round(mine.Average(r => r.Stars), 2),
                    mine.Count, offered);
            })
            .Where(p => p.OfferedSkills.Count > 0)
            .OrderByDescending(p => p.AverageRating).ThenByDescending(p => p.RatingsCount)
            .Take(6).ToList();
        var open = requests.Query()
            .Where(r => r.Status == RequestStatus.Open && !r.IsPendingReview
                && r.TargetProviderId == null)
            .OrderByDescending(r => r.CreatedAtUtc).Take(6).ToList()
            .Select(r => new LandingRequestDto(r.Title,
                skillMap.TryGetValue(r.SkillId, out var sk) ? sk.NameAr : "—",
                r.City, r.CompensationType.ToString(), r.BudgetAmount,
                r.BudgetCurrency?.ToString())).ToList();
        return new LandingDto(providers.Count,
            skills.Query().Count(s => s.IsActive),
            requests.Query().Count(r => r.Status == RequestStatus.Open && !r.IsPendingReview),
            requests.Query().Count(r => r.Status == RequestStatus.Completed),
            featured, open,
            skills.Query().Where(s => s.IsActive).Select(s => s.Category)
                .Distinct().OrderBy(c => c).ToList());
    }
}
