namespace SkillSync.Domain.Common;

/// <summary>Outcome of an operation that can fail with a stable error code.</summary>
public sealed class Result
{
    public bool IsSuccess { get; }
    public string? ErrorCode { get; }
    public string? ErrorMessage { get; }

    private Result(bool success, string? code, string? message)
        => (IsSuccess, ErrorCode, ErrorMessage) = (success, code, message);

    public static Result Success() => new(true, null, null);
    public static Result Failure(string code, string message) => new(false, code, message);
}

/// <summary>Outcome carrying a value on success.</summary>
public sealed class Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public string? ErrorCode { get; }
    public string? ErrorMessage { get; }

    private Result(bool success, T? value, string? code, string? message)
        => (IsSuccess, Value, ErrorCode, ErrorMessage) = (success, value, code, message);

    public static Result<T> Success(T value) => new(true, value, null, null);
    public static Result<T> Failure(string code, string message) => new(false, default, code, message);
}

/// <summary>Stable error codes returned by the API (never localized text as contract).</summary>
public static class ErrorCodes
{
    public const string Validation = "validation_error";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string Conflict = "conflict";
    public const string InvalidState = "invalid_state";
    public const string Suspended = "account_suspended";
    public const string Blocked = "blocked";
    public const string Profanity = "profanity_detected";
    public const string RateLimited = "rate_limited";
    public const string PendingReview = "pending_review";
}
