using Ielts.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ielts.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// Applies pending migrations (when Database:MigrateOnStartup) and imports seed content
    /// (when Database:SeedOnStartup). Seed import is idempotent: content is upserted by slug/code.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (config.GetValue("Database:MigrateOnStartup", true))
        {
            logger.LogInformation("Applying database migrations...");
            await db.Database.MigrateAsync();
        }

        if (config.GetValue("Database:SeedOnStartup", true))
        {
            var seeder = scope.ServiceProvider.GetRequiredService<ContentSeeder>();
            await seeder.SeedAsync(CancellationToken.None);
        }
    }
}
