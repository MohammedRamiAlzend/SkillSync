using System.Text.RegularExpressions;
using SkillSync.Application.Abstractions;
using SkillSync.Application.Dtos;
using SkillSync.Application.Permissions;
using SkillSync.Domain.Common;
using SkillSync.Domain.Entities;

namespace SkillSync.Application.Services;

public sealed partial class AuthService(
    IRepository<User> users,
    IUnitOfWork uow,
    IPasswordHasher hasher,
    IJwtTokenService jwt,
    IClock clock,
    Mapping mapping)
{
    public async Task<Result<AuthResponse>> RegisterAsync(RegisterRequest req, CancellationToken ct = default)
    {
        var username = req.Username.Trim().ToLowerInvariant();
        var email = req.Email.Trim().ToLowerInvariant();
        if (!UsernameRegex().IsMatch(username))
            return Fail("اسم المستخدم يجب أن يكون 3–30 حرفاً إنجليزياً أو رقماً أو _ أو .");
        if (!email.Contains('@') || email.Length < 5)
            return Fail("البريد الإلكتروني غير صالح");
        if (req.Password.Length < 8)
            return Fail("كلمة المرور يجب أن تكون 8 أحرف على الأقل");
        if (string.IsNullOrWhiteSpace(req.DisplayName) || string.IsNullOrWhiteSpace(req.City))
            return Fail("الاسم والمدينة مطلوبان");
        if (await users.AnyAsync(u => u.Username == username, ct))
            return Result<AuthResponse>.Failure(ErrorCodes.Conflict, "اسم المستخدم مستخدم من قبل");
        if (await users.AnyAsync(u => u.Email == email, ct))
            return Result<AuthResponse>.Failure(ErrorCodes.Conflict, "البريد الإلكتروني مسجل من قبل");

        var user = new User
        {
            Username = username,
            Email = email,
            PasswordHash = hasher.Hash(req.Password),
            DisplayName = req.DisplayName.Trim(),
            City = req.City.Trim(),
            PublicSlug = username,
            // New accounts' content is reviewed before publishing (2026-12-20).
            ModerationStatus = ModerationStatus.PendingReview,
            SearchText = ArabicNormalizer.Normalize(
                $"{req.DisplayName} {req.City} {username}"),
            CreatedAtUtc = clock.UtcNow,
        };
        await users.AddAsync(user, ct);
        await uow.SaveChangesAsync(ct);
        return Result<AuthResponse>.Success(await BuildAuthAsync(user, ct));
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest req, CancellationToken ct = default)
    {
        var key = req.UsernameOrEmail.Trim().ToLowerInvariant();
        var user = await users.FirstOrDefaultAsync(u => u.Username == key || u.Email == key, ct);
        // Same message for unknown user and wrong password (no account enumeration).
        if (user is null || !hasher.Verify(req.Password, user.PasswordHash))
            return Result<AuthResponse>.Failure(ErrorCodes.Unauthorized, "بيانات الدخول غير صحيحة");
        if (user.IsSuspended)
            return Result<AuthResponse>.Failure(ErrorCodes.Suspended, "هذا الحساب موقوف، تواصل مع الإدارة");
        user.LastLoginAtUtc = clock.UtcNow;
        await uow.SaveChangesAsync(ct);
        return Result<AuthResponse>.Success(await BuildAuthAsync(user, ct));
    }

    public async Task<Result<UserDto>> MeAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct);
        return user is null
            ? Result<UserDto>.Failure(ErrorCodes.NotFound, "المستخدم غير موجود")
            : Result<UserDto>.Success(await mapping.ToUserDtoAsync(user, ct, user.Id));
    }

    private async Task<AuthResponse> BuildAuthAsync(User user, CancellationToken ct)
    {
        var actions = PermissionCatalog.ForUser(user.IsAdmin);
        return new AuthResponse(jwt.CreateToken(user, actions),
            await mapping.ToUserDtoAsync(user, ct, user.Id), actions);
    }

    private static Result<AuthResponse> Fail(string message)
        => Result<AuthResponse>.Failure(ErrorCodes.Validation, message);

    [GeneratedRegex("^[a-z0-9][a-z0-9_.]{1,28}[a-z0-9]$")]
    private static partial Regex UsernameRegex();
}
