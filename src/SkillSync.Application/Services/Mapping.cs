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
    public async Task<UserDto> ToUserDtoAsync(User u, CancellationToken ct = default)
    {
        var userRatings = ratings.Query().Where(r => r.RateeId == u.Id && !r.IsHidden).ToList();
        var completed = requests.Query().Count(r => r.Status == RequestStatus.Completed
            && (r.RequesterId == u.Id || r.ProviderId == u.Id));
        await Task.CompletedTask;
        return new UserDto(u.Id, u.Username, u.Email, u.DisplayName, u.City, u.Bio, u.AvatarColor,
            u.IsAdmin,
            userRatings.Count == 0 ? 0 : Math.Round(userRatings.Average(r => r.Stars), 2),
            userRatings.Count, completed, u.CreatedAtUtc);
    }

    public async Task<string> NameOfAsync(Guid userId, CancellationToken ct = default)
        => (await users.GetByIdAsync(userId, ct))?.DisplayName ?? "—";

    public static UserSkillDto ToUserSkillDto(UserSkill us, Skill skill) => new(
        us.Id, skill.Id, skill.NameAr, skill.NameEn, skill.Category,
        us.Direction.ToString(), us.Level.ToString(), us.Description, us.IndicativePrice, us.PriceCurrency?.ToString());

    public static PortfolioItemDto ToPortfolioDto(PortfolioItem p)
        => new(p.Id, p.Title, p.Description, p.ImageUrl, p.LinkUrl);
}
