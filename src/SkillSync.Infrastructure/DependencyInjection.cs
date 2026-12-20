using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SkillSync.Application.Abstractions;
using SkillSync.Infrastructure.Documents;
using SkillSync.Infrastructure.Persistence;
using SkillSync.Infrastructure.Security;
using SkillSync.Infrastructure.Seeding;

namespace SkillSync.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration config)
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
        return services;
    }
}
