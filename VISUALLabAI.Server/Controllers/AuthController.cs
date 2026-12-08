using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VISUALLabAI.Application.Classes;
using VISUALLabAI.Domain;
using VISUALLabAI.Infrastructure.Identity;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Server.Controllers;

public sealed record UserDto(int Id, string FullName, string Email, IReadOnlyList<string> Roles, string ExplanationLevel);
public sealed record MeDto(bool IsAuthenticated, UserDto? User);

public sealed record RegisterRequest(
    [Required, StringLength(150, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [StringLength(30)] string? StudentNo,
    string? JoinCode,
    bool AcceptPrivacy);

public sealed record LoginRequest([Required] string Email, [Required] string Password, bool RememberMe);

/// <summary>
/// Cookie-based sign-in for the React app (FR-AUTH-01). Every response that changes who the user is
/// also issues a fresh XSRF-TOKEN cookie, which the client echoes in the X-XSRF-TOKEN header (NFR-SEC-03).
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IAntiforgery antiforgery,
    IOptions<BootstrapOptions> bootstrap,
    VisuaLabDbContext db) : ControllerBase
{
    public const string XsrfCookie = "XSRF-TOKEN";

    [HttpGet("me")]
    [IgnoreAntiforgeryToken]
    public async Task<MeDto> Me()
    {
        IssueXsrf();
        if (User.Identity?.IsAuthenticated != true) return new MeDto(false, null);
        var user = await users.GetUserAsync(User);
        return user is null ? new MeDto(false, null) : new MeDto(true, ToDto(user, User));
    }

    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<MeDto>> Register(RegisterRequest req, CancellationToken ct)
    {
        if (!req.AcceptPrivacy)
            return Problem(title: "Please read and accept the privacy notice to create an account.", statusCode: 400);

        Domain.Classes.Section? section = null;
        if (!string.IsNullOrWhiteSpace(req.JoinCode))
        {
            var code = JoinCode.Normalize(req.JoinCode);
            section = code is null ? null : await db.Sections.FirstOrDefaultAsync(s => s.JoinCode == code && !s.IsArchived, ct);
            if (section is null)
                return Problem(title: "That class join code wasn’t found. Leave it blank to join a class later.", statusCode: 400);
        }

        var user = new AppUser
        {
            UserName = req.Email.Trim(),
            Email = req.Email.Trim(),
            FullName = req.FullName.Trim(),
            StudentNo = string.IsNullOrWhiteSpace(req.StudentNo) ? null : req.StudentNo.Trim(),
            PrivacyAcceptedAt = DateTime.UtcNow,
        };
        var created = await users.CreateAsync(user, req.Password);
        if (!created.Succeeded)
        {
            var errors = created.Errors.Select(e => e.Code.StartsWith("Duplicate")
                ? "An account with this email already exists." : e.Description).Distinct().ToArray();
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["account"] = errors })
                { Title = errors[0] });
        }

        if (bootstrap.Value.IsBootstrapAdmin(user.Email)) await IdentitySeeder.EnsureAdminAsync(users, user);
        else await users.AddToRoleAsync(user, Roles.Student);

        if (section is not null)
        {
            db.Enrollments.Add(new Domain.Classes.Enrollment { SectionId = section.SectionId, StudentId = user.Id });
            await db.SaveChangesAsync(ct);
        }

        return await SignInAndDescribe(user, persistent: false);
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<MeDto>> Login(LoginRequest req)
    {
        const string bad = "Email or password is incorrect.";
        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null) return Problem(title: bad, statusCode: 400);
        if (!user.IsActive) return Problem(title: "This account has been deactivated. Ask your administrator.", statusCode: 403);

        var result = await signIn.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return Problem(title: "Too many failed attempts. Try again in 15 minutes.", statusCode: 429);
        if (!result.Succeeded) return Problem(title: bad, statusCode: 400);

        return await SignInAndDescribe(user, req.RememberMe);
    }

    [HttpPost("logout")]
    public async Task<MeDto> Logout()
    {
        await signIn.SignOutAsync();
        HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
        IssueXsrf();
        return new MeDto(false, null);
    }

    // ---------- helpers ----------

    private async Task<MeDto> SignInAndDescribe(AppUser user, bool persistent)
    {
        await signIn.SignInAsync(user, persistent);
        // The new cookie only applies to the next request; describe this one as the signed-in user.
        HttpContext.User = await signIn.CreateUserPrincipalAsync(user);
        IssueXsrf();
        return new MeDto(true, ToDto(user, HttpContext.User));
    }

    private void IssueXsrf()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        Response.Cookies.Append(XsrfCookie, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,          // the React app reads it and sends it back as a header
            SameSite = SameSiteMode.Strict,
            Secure = Request.IsHttps,
            Path = "/",
        });
    }

    private static UserDto ToDto(AppUser u, ClaimsPrincipal principal) => new(
        u.Id, u.FullName, u.Email!,
        Roles.All.Where(principal.IsInRole).ToList(),
        u.ExplanationLevel);
}
