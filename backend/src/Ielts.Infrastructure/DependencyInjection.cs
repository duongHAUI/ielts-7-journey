using Ielts.Application.Common;
using Ielts.Domain.Users;
using Ielts.Infrastructure.Persistence;
using Ielts.Infrastructure.Seed;
using Ielts.Infrastructure.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ielts.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Default")
                 ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AppDbContext>(o => o
            .UseNpgsql(cs));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddIdentityCore<AppUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        services.Configure<StorageOptions>(config.GetSection("Storage"));
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddScoped<IUserDataEraser, UserDataEraser>();
        services.AddScoped<ContentSeeder>();
        services.AddSingleton<TagCatalog>();
        services.AddSingleton<Ielts.Application.Analytics.ITagCatalog>(sp => sp.GetRequiredService<TagCatalog>());
        services.AddSingleton<Ielts.Application.Writing.ITagCatalogKeys>(sp => sp.GetRequiredService<TagCatalog>());

        // ---- AI provider (keys only from configuration / environment, never from the client)
        services.Configure<Ielts.Application.Ai.AiOptions>(config.GetSection("Ai"));
        services.PostConfigure<Ielts.Application.Ai.AiOptions>(o =>
        {
            o.Anthropic.ApiKey ??= Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
            o.OpenAi.ApiKey ??= Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            o.AzureSpeech.Key ??= Environment.GetEnvironmentVariable("AZURE_SPEECH_KEY");
            o.AzureSpeech.Region ??= Environment.GetEnvironmentVariable("AZURE_SPEECH_REGION");
        });
        services.AddSingleton<Ielts.Application.Ai.IAiTextClient>(sp =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Ielts.Application.Ai.AiOptions>>().Value;
            var useAnthropic = o.Provider.Equals("anthropic", StringComparison.OrdinalIgnoreCase)
                               || (string.IsNullOrEmpty(o.Provider) && !string.IsNullOrWhiteSpace(o.Anthropic.ApiKey));
            return useAnthropic && !string.IsNullOrWhiteSpace(o.Anthropic.ApiKey)
                ? ActivatorUtilities.CreateInstance<Ai.AnthropicTextClient>(sp)
                : new Ai.UnavailableAiTextClient();
        });

        return services;
    }
}
