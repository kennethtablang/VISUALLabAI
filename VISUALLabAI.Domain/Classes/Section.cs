using VISUALLabAI.Domain.Catalog;

namespace VISUALLabAI.Domain.Classes;

/// <summary>A class section an instructor teaches, e.g. "BSIT 2A" for DSA, 2026–2027, 1st term (FR-INS-01).</summary>
public class Section
{
    public int SectionId { get; set; }

    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }

    /// <summary>User id of the instructor who owns the section.</summary>
    public int InstructorId { get; set; }

    public required string Name { get; set; }
    public required string SchoolYear { get; set; }
    public required string Term { get; set; }

    /// <summary>Code students type to join (FR-AUTH-03). Unique (DR-01).</summary>
    public required string JoinCode { get; set; }

    /// <summary>Optional section-wide daily AI request pool (GW-08). Null = no pool.</summary>
    public int? DailyAiPool { get; set; }

    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Enrollment> Enrollments { get; set; } = [];
}
