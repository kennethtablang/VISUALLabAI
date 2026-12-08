namespace VISUALLabAI.Application.Visualization;

/// <summary>
/// One atomic state transition with its full state snapshot (SRS §8.3).
/// Every step carries the complete state so stepping backward is exact (FR-VIS-05).
/// </summary>
public sealed record Step
{
    public required int Index { get; init; }

    /// <summary>Topic-family action, e.g. "compare", "swap", "markSorted", "push", "visit".</summary>
    public required string Action { get; init; }

    /// <summary>Indices / node ids the action is about (e.g. the compared pair).</summary>
    public IReadOnlyList<int> Targets { get; init; } = [];

    /// <summary>1-based line in the code listings to highlight; 0 = none.</summary>
    public int CodeLine { get; init; }

    /// <summary>Variables panel values (FR-VIS-08). Null renders as "–".</summary>
    public IReadOnlyDictionary<string, object?> Variables { get; init; } = new Dictionary<string, object?>();

    /// <summary>Topic-specific state snapshot the renderer draws. Serialized by runtime type.</summary>
    public required object State { get; init; }

    /// <summary>Operation counters (FR-VIS-17), e.g. comparisons, swaps.</summary>
    public IReadOnlyDictionary<string, int> Counters { get; init; } = new Dictionary<string, int>();

    /// <summary>Template narration (no AI). Always present (FR-VIS-09).</summary>
    public required string Narration { get; init; }

    /// <summary>Eligible for Predict Mode questions (FR-MODE-03).</summary>
    public bool Predictable { get; init; }
}
