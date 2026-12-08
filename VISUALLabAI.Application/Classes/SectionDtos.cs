namespace VISUALLabAI.Application.Classes;

/// <param name="JoinCode">Only filled for the section's instructor and administrators.</param>
public sealed record SectionDto(
    int Id,
    string SubjectSlug,
    string SubjectName,
    string Name,
    string SchoolYear,
    string Term,
    string? JoinCode,
    string InstructorName,
    int StudentCount,
    DateTime? EnrolledAt);

public sealed record CreateSectionRequest(string SubjectSlug, string Name, string SchoolYear, string Term);

public sealed record JoinSectionRequest(string Code);

public sealed record RosterEntryDto(int UserId, string FullName, string Email, string? StudentNo, DateTime EnrolledAt);

/// <summary>Who is asking; services use it for ownership checks.</summary>
public sealed record Caller(int UserId, bool IsInstructor, bool IsAdmin);
