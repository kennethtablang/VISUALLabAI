namespace VISUALLabAI.Infrastructure.Identity;

/// <summary>
/// "Bootstrap" configuration section. Accounts registered with one of these emails become
/// Administrator + Instructor. No password is stored in configuration.
/// </summary>
public sealed class BootstrapOptions
{
    public const string Section = "Bootstrap";
    public List<string> Administrators { get; set; } = [];

    public bool IsBootstrapAdmin(string? email) =>
        email is not null && Administrators.Any(a => string.Equals(a.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
}
