using System.Text.RegularExpressions;
using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Application.Permissions;
using SkillSync.Domain.Common;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

/// <summary>
/// Google/GitHub sign-in (settled with Rami 2026-12-21). Rules:
/// a brand-new OAuth account passes the same content review as a normal
/// registration (PendingReview); a verified provider e-mail matching an
/// existing account links to it instead of duplicating; normal
/// username/password registration stays available.
/// </summary>
public sealed partial class ExternalAuthService(
    IRepository<User> users,
    IRepository<ExternalLogin> externalLogins,
    IUnitOfWork uow,
    IPasswordHasher hasher,
    IJwtTokenService jwt,
    IClock clock,
    Mapping mapping,
    IEnumerable<IExternalAuthProvider> providers)
{
    public IReadOnlyList<(string Provider, bool Configured)> Providers() =>
        providers.Select(p => (p.Name, p.IsConfigured)).ToList();

    public IExternalAuthProvider? FindProvider(string name) =>
        providers.FirstOrDefault(p =>
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    public async Task<Result<AuthResponse>> SignInAsync(
        string providerName, string code, string redirectUri,
        CancellationToken ct = default)
    {
        var provider = FindProvider(providerName);
        if (provider is null || !provider.IsConfigured)
            return Result<AuthResponse>.Failure(ErrorCodes.Validation,
                "الدخول بهذه الجهة غير مفعّل حالياً");
        var identity = await provider.ExchangeCodeAsync(code, redirectUri, ct);
        if (identity is null || string.IsNullOrWhiteSpace(identity.ProviderUserId))
            return Result<AuthResponse>.Failure(ErrorCodes.Unauthorized,
                "تعذّر إتمام الدخول، حاول مرة أخرى");
        return await ResolveAsync(provider.Name, identity, ct);
    }

    /// <summary>Link-or-create resolution, separated for direct testing.</summary>
    public async Task<Result<AuthResponse>> ResolveAsync(
        string providerName, ExternalIdentity identity, CancellationToken ct = default)
    {
        var email = identity.Email?.Trim().ToLowerInvariant();

        // 1) Already linked identity signs straight into its account.
        var link = await externalLogins.FirstOrDefaultAsync(
            l => l.Provider == providerName && l.ProviderUserId == identity.ProviderUserId, ct);
        if (link is not null)
        {
            var linked = await users.GetByIdAsync(link.UserId, ct);
            if (linked is null)
                return Result<AuthResponse>.Failure(ErrorCodes.NotFound, "المستخدم غير موجود");
            return await FinishAsync(linked, ct);
        }

        // Linking or creating by e-mail needs a verified address, otherwise
        // anyone could claim another person's account.
        if (string.IsNullOrWhiteSpace(email) || !identity.EmailVerified)
            return Result<AuthResponse>.Failure(ErrorCodes.Validation,
                "نحتاج بريداً إلكترونياً موثّقاً من جهة الدخول لإتمام التسجيل");

        // 2) Verified e-mail matching an existing account links to it.
        var existing = await users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (existing is not null)
        {
            await externalLogins.AddAsync(new ExternalLogin
            {
                UserId = existing.Id, Provider = providerName,
                ProviderUserId = identity.ProviderUserId, Email = email,
                CreatedAtUtc = clock.UtcNow,
            }, ct);
            await uow.SaveChangesAsync(ct);
            return await FinishAsync(existing, ct);
        }

        // 3) New account: same content review as normal registration.
        var username = await UniqueUsernameAsync(identity.UsernameHint, email, ct);
        var displayName = string.IsNullOrWhiteSpace(identity.DisplayName)
            ? username : identity.DisplayName.Trim();
        var user = new User
        {
            Username = username,
            Email = email,
            // Unusable random password: OAuth users sign in via the provider.
            PasswordHash = hasher.Hash(Guid.NewGuid().ToString("N")),
            DisplayName = displayName,
            City = "",
            PublicSlug = username,
            ModerationStatus = ModerationStatus.PendingReview,
            SearchText = ArabicNormalizer.Normalize($"{displayName} {username}"),
            CreatedAtUtc = clock.UtcNow,
        };
        await users.AddAsync(user, ct);
        await externalLogins.AddAsync(new ExternalLogin
        {
            UserId = user.Id, Provider = providerName,
            ProviderUserId = identity.ProviderUserId, Email = email,
            CreatedAtUtc = clock.UtcNow,
        }, ct);
        await uow.SaveChangesAsync(ct);
        return await FinishAsync(user, ct);
    }

    private async Task<Result<AuthResponse>> FinishAsync(User user, CancellationToken ct)
    {
        if (user.IsSuspended)
            return Result<AuthResponse>.Failure(ErrorCodes.Suspended,
                "هذا الحساب موقوف، تواصل مع الإدارة");
        user.LastLoginAtUtc = clock.UtcNow;
        await uow.SaveChangesAsync(ct);
        var actions = PermissionCatalog.ForUser(user.IsAdmin);
        return Result<AuthResponse>.Success(new AuthResponse(
            jwt.CreateToken(user, actions),
            await mapping.ToUserDtoAsync(user, ct, user.Id), actions));
    }

    private async Task<string> UniqueUsernameAsync(
        string? hint, string email, CancellationToken ct)
    {
        var baseName = Sanitize(hint) ?? Sanitize(email.Split('@')[0]) ?? "user";
        if (baseName.Length < 3) baseName = (baseName + "user")[..Math.Max(3, baseName.Length + 4)];
        var candidate = baseName[..Math.Min(28, baseName.Length)];
        for (var i = 1; await users.AnyAsync(u => u.Username == candidate, ct); i++)
        {
            var suffix = i.ToString();
            candidate = baseName[..Math.Min(30 - suffix.Length, baseName.Length)] + suffix;
        }
        return candidate;
    }

    private static string? Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var cleaned = InvalidUsernameChars().Replace(value.Trim().ToLowerInvariant(), "");
        cleaned = cleaned.Trim('.', '_');
        return cleaned.Length == 0 ? null : cleaned;
    }

    [GeneratedRegex("[^a-z0-9_.]")]
    private static partial Regex InvalidUsernameChars();
}
