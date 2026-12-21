using System.Net.Http.Headers;
using System.Text.Json;
using SkillSync.Application.Abstractions;

namespace SkillSync.Infrastructure.Auth;

/// <summary>
/// Google/GitHub OAuth providers (2026-12-21). Client id/secret come from
/// configuration/environment only (OAuth:Google:ClientId etc.) — never the
/// repo. Without them the provider is explicitly Unconfigured and its
/// sign-in button is hidden. OAuth:DevSimulation=true stands in locally
/// (Development only, refused elsewhere at startup) so the full flow can be
/// exercised before real app registrations exist.
/// </summary>
public abstract class OAuthProviderBase(string? clientId, string? clientSecret, bool devSimulation)
    : IExternalAuthProvider
{
    protected static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    protected string? ClientId { get; } = clientId;
    protected string? ClientSecret { get; } = clientSecret;
    protected bool DevSimulation { get; } = devSimulation;

    public abstract string Name { get; }
    public bool IsConfigured =>
        DevSimulation || (!string.IsNullOrWhiteSpace(ClientId)
                          && !string.IsNullOrWhiteSpace(ClientSecret));

    public string BuildAuthorizeUrl(string state, string redirectUri)
    {
        if (DevSimulation && string.IsNullOrWhiteSpace(ClientId))
        {
            // Simulated consent: bounce straight to our own callback with a
            // clearly-marked dev code carrying the simulated e-mail.
            var email = Uri.EscapeDataString($"dev.{Name}@example.com");
            return $"{redirectUri}?code=dev:{email}&state={Uri.EscapeDataString(state)}";
        }
        return BuildRealAuthorizeUrl(state, redirectUri);
    }

    protected abstract string BuildRealAuthorizeUrl(string state, string redirectUri);

    public async Task<ExternalIdentity?> ExchangeCodeAsync(
        string code, string redirectUri, CancellationToken ct = default)
    {
        if (DevSimulation && code.StartsWith("dev:", StringComparison.Ordinal))
        {
            var email = Uri.UnescapeDataString(code[4..]);
            return new ExternalIdentity(
                $"dev-{Name}-{email}", email, EmailVerified: true,
                DisplayName: Name == "google" ? "مستخدم غوغل التجريبي" : "مستخدم GitHub التجريبي",
                UsernameHint: email.Split('@')[0]);
        }
        try
        {
            return await ExchangeRealCodeAsync(code, redirectUri, ct);
        }
        catch
        {
            // Provider/network failure: report as a failed sign-in, never
            // leak provider payloads or secrets into logs/responses.
            return null;
        }
    }

    protected abstract Task<ExternalIdentity?> ExchangeRealCodeAsync(
        string code, string redirectUri, CancellationToken ct);

    protected static string Q(string value) => Uri.EscapeDataString(value);

    protected static async Task<JsonDocument?> PostFormAsync(
        string url, Dictionary<string, string> form, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(form),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await Http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    protected static async Task<JsonDocument?> GetJsonAsync(
        string url, string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.ParseAdd("SkillSync");
        using var response = await Http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    protected static string? Str(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

public sealed class GoogleOAuthProvider(string? clientId, string? clientSecret, bool devSimulation)
    : OAuthProviderBase(clientId, clientSecret, devSimulation)
{
    public override string Name => "google";

    protected override string BuildRealAuthorizeUrl(string state, string redirectUri) =>
        "https://accounts.google.com/o/oauth2/v2/auth"
        + $"?client_id={Q(ClientId!)}&redirect_uri={Q(redirectUri)}"
        + "&response_type=code&scope=openid%20email%20profile"
        + $"&state={Q(state)}&prompt=select_account";

    protected override async Task<ExternalIdentity?> ExchangeRealCodeAsync(
        string code, string redirectUri, CancellationToken ct)
    {
        using var token = await PostFormAsync("https://oauth2.googleapis.com/token",
            new Dictionary<string, string>
            {
                ["code"] = code, ["client_id"] = ClientId!,
                ["client_secret"] = ClientSecret!, ["redirect_uri"] = redirectUri,
                ["grant_type"] = "authorization_code",
            }, ct);
        var accessToken = token is null ? null : Str(token.RootElement, "access_token");
        if (accessToken is null) return null;
        using var info = await GetJsonAsync(
            "https://openidconnect.googleapis.com/v1/userinfo", accessToken, ct);
        if (info is null) return null;
        var root = info.RootElement;
        var sub = Str(root, "sub");
        if (sub is null) return null;
        var verified = root.TryGetProperty("email_verified", out var v)
                       && v.ValueKind == JsonValueKind.True;
        return new ExternalIdentity(sub, Str(root, "email"), verified,
            Str(root, "name"), Str(root, "email")?.Split('@')[0]);
    }
}

public sealed class GitHubOAuthProvider(string? clientId, string? clientSecret, bool devSimulation)
    : OAuthProviderBase(clientId, clientSecret, devSimulation)
{
    public override string Name => "github";

    protected override string BuildRealAuthorizeUrl(string state, string redirectUri) =>
        "https://github.com/login/oauth/authorize"
        + $"?client_id={Q(ClientId!)}&redirect_uri={Q(redirectUri)}"
        + $"&scope=read%3Auser%20user%3Aemail&state={Q(state)}";

    protected override async Task<ExternalIdentity?> ExchangeRealCodeAsync(
        string code, string redirectUri, CancellationToken ct)
    {
        using var token = await PostFormAsync("https://github.com/login/oauth/access_token",
            new Dictionary<string, string>
            {
                ["code"] = code, ["client_id"] = ClientId!,
                ["client_secret"] = ClientSecret!, ["redirect_uri"] = redirectUri,
            }, ct);
        var accessToken = token is null ? null : Str(token.RootElement, "access_token");
        if (accessToken is null) return null;
        using var user = await GetJsonAsync("https://api.github.com/user", accessToken, ct);
        if (user is null) return null;
        var root = user.RootElement;
        var id = root.TryGetProperty("id", out var idValue)
            ? idValue.GetRawText() : null;
        if (id is null) return null;

        // The profile e-mail may be private/unverified: take the primary
        // verified address from /user/emails for account linking.
        string? email = null;
        var verified = false;
        using var emails = await GetJsonAsync("https://api.github.com/user/emails", accessToken, ct);
        if (emails is not null && emails.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in emails.RootElement.EnumerateArray())
            {
                var isPrimary = entry.TryGetProperty("primary", out var p)
                                && p.ValueKind == JsonValueKind.True;
                var isVerified = entry.TryGetProperty("verified", out var vf)
                                 && vf.ValueKind == JsonValueKind.True;
                if (isPrimary && isVerified)
                {
                    email = Str(entry, "email");
                    verified = true;
                    break;
                }
            }
        }
        return new ExternalIdentity(id, email, verified,
            Str(root, "name") ?? Str(root, "login"), Str(root, "login"));
    }
}
