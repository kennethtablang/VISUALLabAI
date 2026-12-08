using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VISUALLabAI.Application;
using VISUALLabAI.Infrastructure;
using VISUALLabAI.Infrastructure.Ai;
using VISUALLabAI.Infrastructure.Catalog;
using VISUALLabAI.Infrastructure.Identity;
using VISUALLabAI.Infrastructure.Persistence;
using VISUALLabAI.Server;

var builder = WebApplication.CreateBuilder(args);

// NFR-SEC-03: every state-changing API call must carry the X-XSRF-TOKEN header.
builder.Services.AddAntiforgery(o => o.HeaderName = "X-XSRF-TOKEN");
builder.Services.AddControllers(o => o.Filters.Add<AntiforgeryFilter>());
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

// Slow down password guessing per client IP, on top of per-account lockout (NFR-SEC-01/04).
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            // A whole lab may sit behind one NAT address, so keep this well above a class size.
            PermitLimit = builder.Configuration.GetValue("RateLimits:AuthPerMinutePerIp", 60),
            Window = TimeSpan.FromMinutes(1),
        }));

    // AI endpoints: a per-user ceiling on top of the daily quota, so nobody can hammer the gateway (GW-07/09).
    o.AddPolicy("ai", ctx => RateLimitPartition.GetSlidingWindowLimiter(
        ctx.User.Identity?.IsAuthenticated == true
            ? "u:" + ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            : "ip:" + ctx.Connection.RemoteIpAddress,
        _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimits:AiPerMinutePerUser", 20),
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 6,
        }));
    o.OnRejected = async (ctx, ct) =>
    {
        if (ctx.HttpContext.Request.Path.StartsWithSegments("/api/ai"))
        {
            await Results.Problem(title: "You're asking very fast. Wait a few seconds and try again.",
                statusCode: StatusCodes.Status429TooManyRequests).ExecuteAsync(ctx.HttpContext);
        }
    };
});

builder.Services.AddVisuaLabApplication();
builder.Services.AddVisuaLabInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<VisuaLabDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<CatalogSeeder>().SeedAsync();
    await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
    await scope.ServiceProvider.GetRequiredService<AiSeeder>().SeedAsync();
}

app.UseDefaultFiles();
app.MapStaticAssets();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapFallbackToFile("/index.html");

app.Run();
