using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SkillSync.Application.Abstractions;
using SkillSync.Domain.Common;
using SkillSync.Domain.Entities;

namespace SkillSync.Api.Middleware;

/// <summary>Requires one named action (`act` claim) on the endpoint.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireActionAttribute(string action) : Attribute, IAsyncAuthorizationFilter
{
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ObjectResult(new { code = ErrorCodes.Unauthorized, message = "سجل الدخول أولاً" })
            { StatusCode = StatusCodes.Status401Unauthorized };
            return Task.CompletedTask;
        }
        if (!user.Claims.Any(c => c.Type == "act" && c.Value == action))
        {
            context.Result = new ObjectResult(new { code = ErrorCodes.Forbidden, message = "ليست لديك صلاحية هذا الإجراء" })
            { StatusCode = StatusCodes.Status403Forbidden };
        }
        return Task.CompletedTask;
    }
}

public static class HttpUserExtensions
{
    public static Guid UserId(this ClaimsPrincipal user)
    {
        var sub = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue("sub");
        return Guid.TryParse(sub, out var id) ? id : Guid.Empty;
    }
}

/// <summary>
/// Logs every unhandled exception and 5xx to SYSTEM_LOGS in the database.
/// Request bodies, passwords and tokens are never read or logged.
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, IServiceScopeFactory scopes)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = Guid.NewGuid().ToString("N")[..12];
        context.Response.Headers["X-Correlation-Id"] = correlationId;
        try
        {
            await next(context);
            if (context.Response.StatusCode >= 500)
                await LogAsync(context, correlationId, "Error", "Http",
                    $"HTTP {context.Response.StatusCode}", null);
        }
        catch (Exception ex)
        {
            await LogAsync(context, correlationId, "Error", "Exception", ex.Message, ex);
            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new
                {
                    code = "server_error",
                    message = "حدث خطأ غير متوقع، حاول مرة أخرى",
                    correlationId,
                });
            }
        }
    }

    private async Task LogAsync(HttpContext context, string correlationId, string level,
        string category, string message, Exception? ex)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var writer = scope.ServiceProvider.GetRequiredService<ISystemLogWriter>();
            var userId = context.User.UserId();
            await writer.WriteAsync(new SystemLog
            {
                TimestampUtc = DateTime.UtcNow,
                Level = level,
                Category = category,
                Message = message.Length > 4000 ? message[..4000] : message,
                ExceptionType = ex?.GetType().FullName,
                StackTrace = ex?.StackTrace,
                RequestMethod = context.Request.Method,
                RequestPath = context.Request.Path.Value,
                StatusCode = context.Response.StatusCode,
                UserId = userId == Guid.Empty ? null : userId,
                CorrelationId = correlationId,
                RemoteIp = context.Connection.RemoteIpAddress?.ToString(),
            });
        }
        catch
        {
            // Logging must never break the response.
        }
    }
}

/// <summary>Maps Result failures to stable HTTP responses.</summary>
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult FromResult<T>(Result<T> result)
        => result.IsSuccess ? Ok(result.Value) : Error(result.ErrorCode, result.ErrorMessage);

    protected IActionResult FromResult(Result result)
        => result.IsSuccess ? Ok(new { ok = true }) : Error(result.ErrorCode, result.ErrorMessage);

    private IActionResult Error(string? code, string? message)
    {
        var status = code switch
        {
            ErrorCodes.Validation or ErrorCodes.Profanity => StatusCodes.Status400BadRequest,
            ErrorCodes.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorCodes.Forbidden or ErrorCodes.Suspended or ErrorCodes.Blocked
                or ErrorCodes.PendingReview => StatusCodes.Status403Forbidden,
            ErrorCodes.RateLimited => StatusCodes.Status429TooManyRequests,
            ErrorCodes.NotFound => StatusCodes.Status404NotFound,
            ErrorCodes.Conflict or ErrorCodes.InvalidState => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        };
        return StatusCode(status, new { code, message });
    }
}
