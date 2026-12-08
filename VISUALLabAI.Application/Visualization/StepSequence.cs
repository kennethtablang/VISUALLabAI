namespace VISUALLabAI.Application.Visualization;

/// <summary>The ordered "ground truth" for one input (SRS §8.3).</summary>
public sealed record StepSequence
{
    public required string TopicKey { get; init; }
    public required string InputHash { get; init; }
    public int TotalSteps => Steps.Count;
    public required IReadOnlyList<Step> Steps { get; init; }

    /// <summary>
    /// Code listings keyed by language ("pseudo", "java", "csharp"). Lines are aligned so
    /// <see cref="Step.CodeLine"/> highlights the same statement in every language (FR-VIS-06/07).
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Code { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>();
}
