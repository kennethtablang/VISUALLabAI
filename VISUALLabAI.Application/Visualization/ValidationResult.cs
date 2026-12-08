namespace VISUALLabAI.Application.Visualization;

/// <summary>Outcome of validating generator input (FR-VIS-11). Errors are user-facing, friendly text.</summary>
public sealed record ValidationResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;

    public static ValidationResult Ok { get; } = new([]);

    public static ValidationResult Fail(params string[] errors) => new(errors);
}
