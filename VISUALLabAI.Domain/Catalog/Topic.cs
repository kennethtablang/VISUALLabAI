namespace VISUALLabAI.Domain.Catalog;

/// <summary>A single visualizable lesson, e.g. "Bubble Sort".</summary>
public class Topic
{
    public int TopicId { get; set; }
    public int TopicGroupId { get; set; }
    public TopicGroup? TopicGroup { get; set; }

    /// <summary>Unique across all subjects; used in /learn/{subjectSlug}/{topicSlug} (FR-NAV-09).</summary>
    public required string Slug { get; set; }

    public required string Title { get; set; }

    /// <summary>One-line subtitle under the large title, e.g. "O(n²) time · O(1) space · stable".</summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Maps to a server step generator and a client renderer (e.g. "dsa.sorting.bubble").
    /// Null while no visualizer has been built for the topic yet.
    /// </summary>
    public string? VisualizerKey { get; set; }

    /// <summary>Space- or comma-separated search keywords (FR-NAV-04).</summary>
    public string? Keywords { get; set; }

    /// <summary>MoSCoW priority from the SRS topic tables: M, S, C or W.</summary>
    public char Priority { get; set; } = 'S';

    public byte Difficulty { get; set; } = 1;
    public string? LessonMarkdown { get; set; }
    public int SortOrder { get; set; }

    public bool IsPublished { get; set; } = true;

    /// <summary>Soft delete flag (DR-04): archived topics keep their history but never show.</summary>
    public bool IsArchived { get; set; }

    public List<Scenario> Scenarios { get; set; } = [];
}
