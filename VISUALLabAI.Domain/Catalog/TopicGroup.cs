namespace VISUALLabAI.Domain.Catalog;

/// <summary>Middle level of the sidebar tree, e.g. "Sorting".</summary>
public class TopicGroup
{
    public int TopicGroupId { get; set; }
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }

    public required string Name { get; set; }
    public int SortOrder { get; set; }

    public List<Topic> Topics { get; set; } = [];
}
