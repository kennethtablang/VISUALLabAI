using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Application.Catalog;
using VISUALLabAI.Application.Classes;
using VISUALLabAI.Application.Users;
using VISUALLabAI.Infrastructure.Ai;
using VISUALLabAI.Infrastructure.Catalog;
using VISUALLabAI.Infrastructure.Classes;
using VISUALLabAI.Infrastructure.Identity;
using VISUALLabAI.Infrastructure.Persistence;
using VISUALLabAI.Infrastructure.Users;

namespace VISUALLabAI.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddVisuaLabInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("VisuaLab")
                 ?? throw new InvalidOperationException("Connection string 'VisuaLab' is not configured.");

        services.AddDbContext<VisuaLabDbContext>(o =>
            o.UseSqlServer(cs, sql => sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

        services.AddVisuaLabIdentity(config);

        services.AddScoped<ICatalogQueries, CatalogQueries>();
        services.AddScoped<ISectionService, SectionService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<CatalogSeeder>();
        services.AddScoped<IdentitySeeder>();

        // AI Gateway (SRS §5.2)
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AiRuntimeState>();
        services.AddSingleton<AiKeyResolver>();
        services.AddSingleton<IChatClientFactory, OpenAiCompatibleChatClientFactory>();
        services.AddScoped<AiUsage>();
        services.AddScoped<IAiService, AiGateway>();
        services.AddScoped<IAiStatusService, AiStatusService>();
        services.AddScoped<IAiAdminService, AiAdminService>();
        services.AddScoped<AiSeeder>();
        return services;
    }

    /// <summary>ASP.NET Core Identity with a cookie for the SPA (FR-AUTH-01/02, NFR-SEC-01).</summary>
    private static void AddVisuaLabIdentity(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<BootstrapOptions>(config.GetSection(BootstrapOptions.Section));

        services
            .AddIdentity<AppUser, IdentityRole<int>>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireLowercase = true;
                o.Password.RequireDigit = true;
                o.Lockout.MaxFailedAccessAttempts = 5;            // NFR-SEC-01
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
                o.SignIn.RequireConfirmedEmail = false;           // no SMTP yet (FR-AUTH-04 is a later step)
            })
            .AddEntityFrameworkStores<VisuaLabDbContext>()
            .AddDefaultTokenProviders();

        // Role/active changes take effect within a minute on other devices.
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = ".VisuaLab.Auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            o.ExpireTimeSpan = TimeSpan.FromDays(14);
            o.SlidingExpiration = true;
            // An API answers with status codes; the React app decides where to go.
            o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
        });
    }
}
