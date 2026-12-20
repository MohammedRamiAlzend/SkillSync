using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

/// <summary>Shared DTO mapping + aggregate lookups used by the services.</summary>
public sealed class Mapping(
    IRepository<User> users,
    IRepository<Rating> ratings,
    IRepository<ServiceRequest> requests)
{
    public async Task<UserDto> ToUserDtoAsync(User u, CancellationToken ct = default, Guid? viewerId = null)
    {
        var userRatings = ratings.Query().Where(r => r.RateeId == u.Id && !r.IsHidden).ToList();
        var completed = requests.Query().Count(r => r.Status == RequestStatus.Completed
            && (r.RequesterId == u.Id || r.ProviderId == u.Id));
        await Task.CompletedTask;
        var isSelf = viewerId == u.Id;
        return new UserDto(u.Id, u.Username,
            isSelf || u.ShowEmail ? u.Email : "", u.DisplayName, u.City, u.Bio, u.AvatarColor,
            u.IsAdmin,
            userRatings.Count == 0 ? 0 : Math.Round(userRatings.Average(r => r.Stars), 2),
            userRatings.Count, completed, u.CreatedAtUtc,
            u.ProfessionalTitle, isSelf || u.ShowPhone ? u.Phone : "",
            string.IsNullOrWhiteSpace(u.PublicSlug) ? u.Username : u.PublicSlug,
            u.AccentColor, u.CoverImageUrl, u.ShowEmail, u.ShowPhone,
            u.CvData is { Length: > 0 }, u.ModerationStatus.ToString());
    }

    public async Task<string> NameOfAsync(Guid userId, CancellationToken ct = default)
        => (await users.GetByIdAsync(userId, ct))?.DisplayName ?? "—";

    public static UserSkillDto ToUserSkillDto(UserSkill us, Skill skill) => new(
        us.Id, skill.Id, skill.NameAr, skill.NameEn, skill.Category,
        us.Direction.ToString(), us.Level.ToString(), us.Description, us.IndicativePrice, us.PriceCurrency?.ToString());

    public static PortfolioItemDto ToPortfolioDto(PortfolioItem p, IReadOnlyDictionary<Guid, Skill>? skillMap = null)
    {
        var relatedIds = p.RelatedSkillIds
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty).ToList();
        var names = skillMap is null
            ? new List<string>()
            : relatedIds.Where(skillMap.ContainsKey).Select(id => skillMap[id].NameAr).ToList();
        return new PortfolioItemDto(p.Id, p.Title, p.Description, p.ImageUrl, p.LinkUrl,
            p.SortOrder, p.IsPinned, relatedIds, names);
    }
}
