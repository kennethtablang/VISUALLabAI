namespace VISUALLabAI.Domain;

/// <summary>User roles (FR-AUTH-02).</summary>
public static class Roles
{
    public const string Student = "Student";
    public const string Instructor = "Instructor";
    public const string Administrator = "Administrator";

    public const string InstructorOrAdmin = Instructor + "," + Administrator;

    public static readonly IReadOnlyList<string> All = [Student, Instructor, Administrator];
}
