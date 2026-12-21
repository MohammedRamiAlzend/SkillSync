using Microsoft.Extensions.DependencyInjection;
using SkillSync.Application.Abstractions;
using SkillSync.Application.Services;

namespace SkillSync.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IClock, SystemClock>();
        services.AddScoped<Mapping>();
        services.AddScoped<AuthService>();
        services.AddScoped<ExternalAuthService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<PortfolioService>();
        services.AddScoped<DiscoveryService>();
        services.AddScoped<RequestService>();
        services.AddScoped<TrustService>();
        services.AddScoped<AdminService>();
        services.AddScoped<LandingService>();
        return services;
    }
}
