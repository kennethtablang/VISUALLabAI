namespace VISUALLabAI.Domain.Catalog;

/// <summary>A saved input configuration for a topic, e.g. [5, 2, 8, 1, 9, 3] for Bubble Sort.</summary>
public class Scenario
{
    public int ScenarioId { get; set; }
    public int TopicId { get; set; }
    public Topic? Topic { get; set; }

    /// <summary>Null for system-seeded scenarios.</summary>
    public int? CreatedBy { get; set; }

    public required string Name { get; set; }

    /// <summary>Generator input as JSON; validated by the generator before insert (DR-05).</summary>
    public required string InputJson { get; set; }

    public bool IsDefault { get; set; }
    public bool IsShared { get; set; }
}
