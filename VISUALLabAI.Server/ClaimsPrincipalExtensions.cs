using System.Security.Claims;
using VISUALLabAI.Application.Classes;
using VISUALLabAI.Domain;

namespace VISUALLabAI.Server;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Draft (unpublished) topics are visible only to Instructors and Administrators (FR-NAV-10).</summary>
    public static bool CanSeeDrafts(this ClaimsPrincipal user) =>
        user.IsInRole(Roles.Instructor) || user.IsInRole(Roles.Administrator);

    public static int UserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? throw new InvalidOperationException("The request is not authenticated."));

    public static Caller ToCaller(this ClaimsPrincipal user) =>
        new(user.UserId(), user.IsInRole(Roles.Instructor), user.IsInRole(Roles.Administrator));
}
