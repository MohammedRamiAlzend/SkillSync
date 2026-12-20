using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

/// <summary>
/// Discovery: search/filter by skill, city and rating, plus suggested
/// matching — people who offer what you want AND want what you offer.
/// Matching is rule-based (no AI matching at launch, settled decision 9).
/// </summary>
public sealed class DiscoveryService(
    IRepository<User> users,
    IRepository<UserSkill> userSkills,
    IRepository<Block> blocks,
    IRepository<Skill> skills,
    ProfileService profiles,
    Mapping mapping)
{
    public async Task<IReadOnlyList<DiscoveryCardDto>> SearchAsync(
        Guid viewerId, string? query, Guid? skillId, string? city, double? minRating,
        CancellationToken ct = default)
    {
        var blockedIds = blocks.Query().Where(b => b.BlockerId == viewerId)
            .Select(b => b.BlockedId).ToHashSet();
        var candidates = users.Query()
            .Where(u => u.Id != viewerId && !u.IsHidden && !u.IsSuspended && !u.IsAdmin
                && u.ModerationStatus == ModerationStatus.Approved)
            .ToList()
            .Where(u => !blockedIds.Contains(u.Id));

        if (!string.IsNullOrWhiteSpace(city))
            candidates = candidates.Where(u => ArabicNormalizer.MatchesAllWords(
                ArabicNormalizer.Normalize(u.City), city));
        if (skillId is not null)
        {
            var withSkill = userSkills.Query()
                .Where(us => us.SkillId == skillId && us.Direction == SkillDirection.Offered)
                .Select(us => us.UserId).ToHashSet();
            candidates = candidates.Where(u => withSkill.Contains(u.Id));
        }
        if (!string.IsNullOrWhiteSpace(query))
        {
            // Arabic-normalized text search over skills and profiles (2026-12-20).
            var matchingSkillIds = skills.Query().ToList()
                .Where(s => ArabicNormalizer.MatchesAllWords(
                    string.IsNullOrWhiteSpace(s.SearchText)
                        ? ArabicNormalizer.Normalize($"{s.NameAr} {s.NameEn} {s.Category}")
                        : s.SearchText, query))
                .Select(s => s.Id).ToHashSet();
            var skillUserIds = userSkills.Query()
                .Where(us => us.Direction == SkillDirection.Offered && matchingSkillIds.Contains(us.SkillId))
                .Select(us => us.UserId).ToHashSet();
            candidates = candidates.Where(u =>
                ArabicNormalizer.MatchesAllWords(
                    string.IsNullOrWhiteSpace(u.SearchText)
                        ? ArabicNormalizer.Normalize($"{u.DisplayName} {u.City} {u.ProfessionalTitle} {u.Bio}")
                        : u.SearchText, query)
                || skillUserIds.Contains(u.Id));
        }

        var cards = new List<DiscoveryCardDto>();
        foreach (var user in candidates)
        {
            var dto = await mapping.ToUserDtoAsync(user, ct);
            if (minRating is not null && dto.AverageRating < minRating.Value) continue;
            var (offered, wanted) = await profiles.SkillsOfAsync(user.Id, ct);
            cards.Add(new DiscoveryCardDto(dto, offered, wanted, 0, ""));
        }
        return cards.OrderByDescending(c => c.User.AverageRating)
            .ThenByDescending(c => c.User.CompletedCount).ToList();
    }

    public async Task<IReadOnlyList<DiscoveryCardDto>> SuggestedMatchesAsync(Guid viewerId, CancellationToken ct = default)
    {
        var myOffered = userSkills.Query()
            .Where(us => us.UserId == viewerId && us.Direction == SkillDirection.Offered)
            .Select(us => us.SkillId).ToHashSet();
        var myWanted = userSkills.Query()
            .Where(us => us.UserId == viewerId && us.Direction == SkillDirection.Wanted)
            .Select(us => us.SkillId).ToHashSet();
        if (myOffered.Count == 0 && myWanted.Count == 0) return [];

        var blockedIds = blocks.Query().Where(b => b.BlockerId == viewerId)
            .Select(b => b.BlockedId).ToHashSet();
        var others = users.Query()
            .Where(u => u.Id != viewerId && !u.IsHidden && !u.IsSuspended && !u.IsAdmin
                && u.ModerationStatus == ModerationStatus.Approved)
            .ToList().Where(u => !blockedIds.Contains(u.Id));

        var cards = new List<DiscoveryCardDto>();
        foreach (var user in others)
        {
            var theirOffered = userSkills.Query()
                .Where(us => us.UserId == user.Id && us.Direction == SkillDirection.Offered)
                .Select(us => us.SkillId).ToHashSet();
            var theirWanted = userSkills.Query()
                .Where(us => us.UserId == user.Id && us.Direction == SkillDirection.Wanted)
                .Select(us => us.SkillId).ToHashSet();
            var givesMe = theirOffered.Intersect(myWanted).Count();
            var wantsMine = theirWanted.Intersect(myOffered).Count();
            if (givesMe == 0 && wantsMine == 0) continue;
            // Two-way exchange scores highest — that is the heart of SkillSync.
            var score = givesMe * 2 + wantsMine * 2 + (givesMe > 0 && wantsMine > 0 ? 3 : 0);
            var reason = (givesMe > 0, wantsMine > 0) switch
            {
                (true, true) => "تبادل متبادل: يقدّم ما تطلبه ويطلب ما تقدّمه",
                (true, false) => "يقدّم مهارة تطلبها",
                _ => "يطلب مهارة تقدّمها",
            };
            var (offered, wanted) = await profiles.SkillsOfAsync(user.Id, ct);
            cards.Add(new DiscoveryCardDto(await mapping.ToUserDtoAsync(user, ct),
                offered, wanted, score, reason));
        }
        return cards.OrderByDescending(c => c.MatchScore)
            .ThenByDescending(c => c.User.AverageRating).ToList();
    }
}
