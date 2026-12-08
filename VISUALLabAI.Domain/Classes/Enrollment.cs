namespace VISUALLabAI.Domain.Classes;

/// <summary>A student's membership in a section. Composite key (SectionId, StudentId).</summary>
public class Enrollment
{
    public int SectionId { get; set; }
    public Section? Section { get; set; }

    /// <summary>User id of the student.</summary>
    public int StudentId { get; set; }

    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;
}
