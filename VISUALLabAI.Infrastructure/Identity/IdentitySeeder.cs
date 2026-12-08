using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VISUALLabAI.Domain;

namespace VISUALLabAI.Infrastructure.Identity;

/// <summary>Creates the three roles and promotes bootstrap administrators that already have accounts.</summary>
public sealed class IdentitySeeder(
    RoleManager<IdentityRole<int>> roles,
    UserManager<AppUser> users,
    IOptions<BootstrapOptions> bootstrap,
    ILogger<IdentitySeeder> log)
{
    public async Task SeedAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<int>(role));
        }

        foreach (var email in bootstrap.Value.Administrators)
        {
            var user = await users.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == users.NormalizeEmail(email));
            if (user is null) continue;
            await EnsureAdminAsync(users, user);
            log.LogInformation("Bootstrap administrator ensured for user {UserId}.", user.Id);
        }
    }

    public static async Task EnsureAdminAsync(UserManager<AppUser> users, AppUser user)
    {
        foreach (var role in new[] { Roles.Administrator, Roles.Instructor })
        {
            if (!await users.IsInRoleAsync(user, role))
                await users.AddToRoleAsync(user, role);
        }
    }
}
