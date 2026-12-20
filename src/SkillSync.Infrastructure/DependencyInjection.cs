using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SkillSync.Application.Abstractions;
using SkillSync.Infrastructure.Documents;
using SkillSync.Infrastructure.Email;
using SkillSync.Infrastructure.Persistence;
using SkillSync.Infrastructure.Security;
using SkillSync.Infrastructure.Seeding;

namespace SkillSync.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration config, bool isDevelopment = false)
    {
        var provider = config["Database:Provider"] ?? "Sqlite";
        var connection = config.GetConnectionString("SkillSync")
            ?? "Data Source=skillsync.db";
        services.AddDbContext<AppDbContext>(options =>
        {
            if (string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
                options.UseSqlServer(connection);
            else
                options.UseSqlite(connection);
        });
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ISystemLogWriter, SystemLogWriter>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<DemoSeeder>();
        services.AddSingleton<ICvGenerator, CvGenerator>();
        // External e-mail alerts: Unconfigured by default; DevSimulation is
        // refused outside Development (2026-12-20). Real provider keys come
        // from configuration/environment at deployment, never the repo.
        var emailProvider = config["Email:Provider"] ?? "Unconfigured";
        if (string.Equals(emailProvider, "DevSimulation", StringComparison.OrdinalIgnoreCase))
        {
            if (!isDevelopment)
                throw new InvalidOperationException(
                    "Email:Provider=DevSimulation is allowed in Development only.");
            services.AddSingleton<IExternalEmailNotifier, DevSimulationEmailNotifier>();
        }
        else if (string.Equals(emailProvider, "Unconfigured", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IExternalEmailNotifier, UnconfiguredEmailNotifier>();
        else
            throw new InvalidOperationException(
                $"Email:Provider '{emailProvider}' has no implementation yet.");
        return services;
    }
}
