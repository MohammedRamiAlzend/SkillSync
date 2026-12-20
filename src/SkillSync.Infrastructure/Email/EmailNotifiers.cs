using SkillSync.Application.Abstractions;

namespace SkillSync.Infrastructure.Email;

/// <summary>
/// Explicit unconfigured e-mail provider (2026-12-20): no real provider is
/// wired until deployment, which Rami deferred. It reports "not sent"
/// honestly instead of pretending, and never throws into the user flow.
/// </summary>
public sealed class UnconfiguredEmailNotifier : IExternalEmailNotifier
{
    public string ProviderName => "Unconfigured";
    public Task<bool> SendAsync(string toEmail, string subject, string body,
        CancellationToken ct = default) => Task.FromResult(false);
}

/// <summary>
/// Development-only simulation: records what would have been sent so the
/// flow can be verified locally. Refused outside Development at startup.
/// </summary>
public sealed class DevSimulationEmailNotifier : IExternalEmailNotifier
{
    private readonly List<(string To, string Subject, string Body)> _sent = [];
    public string ProviderName => "DevSimulation";
    public IReadOnlyList<(string To, string Subject, string Body)> Sent => _sent;

    public Task<bool> SendAsync(string toEmail, string subject, string body,
        CancellationToken ct = default)
    {
        lock (_sent) _sent.Add((toEmail, subject, body));
        Console.WriteLine($"[DevSimulation email] to={toEmail} subject={subject}");
        return Task.FromResult(true);
    }
}
