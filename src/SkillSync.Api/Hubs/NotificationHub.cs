using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SkillSync.Api.Middleware;
using SkillSync.Application.Abstractions;

namespace SkillSync.Api.Hubs;

/// <summary>
/// Live notifications over SignalR (2026-12-20). Each authenticated user
/// joins their own group; the stored notification remains the source of
/// truth, the push only removes the need for manual refresh.
/// </summary>
[Authorize]
public sealed class NotificationHub : Hub
{
    public static string GroupFor(Guid userId) => $"user:{userId}";

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.UserId() ?? Guid.Empty;
        if (userId != Guid.Empty)
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(userId));
        await base.OnConnectedAsync();
    }
}

public sealed class SignalRRealtimeNotifier(IHubContext<NotificationHub> hub)
    : IRealtimeNotifier
{
    public Task NotifyUserAsync(Guid userId, string kind, string title, string body,
        Guid? relatedRequestId, CancellationToken ct = default)
        => hub.Clients.Group(NotificationHub.GroupFor(userId))
            .SendAsync("notification", new { kind, title, body, relatedRequestId }, ct);
}
