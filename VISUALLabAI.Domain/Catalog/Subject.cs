namespace VISUALLabAI.Domain.Catalog;

/// <summary>Top level of the sidebar tree (SRS §3.1, FR-NAV-01).</summary>
public class Subject
{
    public int SubjectId { get; set; }

    /// <summary>Course code shown under the name, e.g. "IT2503" (FR-NAV-03). Optional.</summary>
    public string? Code { get; set; }

    public required string Name { get; set; }

    /// <summary>Shorter label for tight spaces, e.g. "OOP in Java".</summary>
    public string? ShortName { get; set; }

    /// <summary>Extra caption under the name, e.g. "HTML, CSS, JS, PHP".</summary>
    public string? Caption { get; set; }

    public required string Slug { get; set; }

    /// <summary>Key of the line icon the client draws (e.g. "dsa", "java", "bolt").</summary>
    public required string IconKey { get; set; }

    public int SortOrder { get; set; }
    public bool IsPublished { get; set; } = true;

    public List<TopicGroup> Groups { get; set; } = [];
}
