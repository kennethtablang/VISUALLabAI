using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>
/// Snapshot for the array renderer used by the sorting and searching topics.
/// </summary>
/// <param name="Array">Values in their current order (what memory holds right now).</param>
/// <param name="Sorted">Indices drawn as sorted (green).</param>
/// <param name="Pointers">Labels drawn under bars, e.g. <c>{ "i": 0, "min": 3 }</c>.</param>
/// <param name="Marks">Extra per-index state keyed by index: <c>min</c>, <c>hole</c>, <c>visited</c>, <c>found</c>.</param>
/// <param name="Range">Active window <c>[lo, hi]</c>; bars outside it are dimmed (binary search).</param>
/// <param name="Key">Value held outside the array (insertion sort's key, a search target).</param>
/// <param name="Pass">1-based outer-loop pass; 0 before the first.</param>
public sealed record ArrayState(
    int[] Array,
    int[] Sorted,
    IReadOnlyDictionary<string, int> Pointers,
    IReadOnlyDictionary<string, string> Marks,
    int[]? Range = null,
    int? Key = null,
    int Pass = 0);

/// <summary>Validation shared by the array topics: <c>{ "array": [..], "target"?: n }</c>.</summary>
public static class ArrayInput
{
    public const int MinValue = 1;
    public const int MaxValue = 99;

    public static ValidationResult Validate(JsonElement input, int minLength, int maxLength,
        bool needsTarget = false, bool mustBeSorted = false)
    {
        if (input.ValueKind != JsonValueKind.Object ||
            !input.TryGetProperty("array", out var array) ||
            array.ValueKind != JsonValueKind.Array)
        {
            return ValidationResult.Fail("Input must be a list of numbers.");
        }

        if (array.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out _)))
            return ValidationResult.Fail("Use whole numbers only, separated by commas.");

        var count = array.GetArrayLength();
        if (count < minLength || count > maxLength)
            return ValidationResult.Fail($"Enter between {minLength} and {maxLength} numbers.");

        var values = array.EnumerateArray().Select(v => v.GetInt32()).ToArray();
        if (values.Any(v => v is < MinValue or > MaxValue))
            return ValidationResult.Fail($"Values must be from {MinValue} to {MaxValue}.");

        if (mustBeSorted && values.Zip(values.Skip(1)).Any(p => p.First > p.Second))
            return ValidationResult.Fail("Binary search needs a list sorted from smallest to largest.");

        if (needsTarget)
        {
            if (!input.TryGetProperty("target", out var target) ||
                target.ValueKind != JsonValueKind.Number || !target.TryGetInt32(out var t))
            {
                return ValidationResult.Fail("Enter a whole number to search for.");
            }

            if (t is < MinValue or > MaxValue)
                return ValidationResult.Fail($"The number to find must be from {MinValue} to {MaxValue}.");
        }

        return ValidationResult.Ok;
    }

    public static int[] Values(JsonElement input) =>
        input.GetProperty("array").EnumerateArray().Select(e => e.GetInt32()).ToArray();

    public static int Target(JsonElement input) => input.GetProperty("target").GetInt32();

    /// <summary>Indices <c>from</c>..<c>to</c> inclusive (empty when from &gt; to).</summary>
    public static int[] Span(int from, int to) => from > to ? [] : Enumerable.Range(from, to - from + 1).ToArray();
}

/// <summary>Collects steps for the array topics so each generator only describes its algorithm.</summary>
internal sealed class ArrayStepBuilder(int[] array)
{
    public List<Step> Steps { get; } = [];
    public int[] A { get; } = array;
    public Dictionary<string, int> Counters { get; } = new();

    public void Add(string action, int line, string narration,
        IReadOnlyList<int>? targets = null,
        int[]? sorted = null,
        Dictionary<string, int>? pointers = null,
        Dictionary<int, string>? marks = null,
        Dictionary<string, object?>? variables = null,
        int[]? range = null, int? key = null, int pass = 0, bool predictable = false)
    {
        Steps.Add(new Step
        {
            Index = Steps.Count,
            Action = action,
            Targets = targets ?? [],
            CodeLine = line,
            Variables = variables ?? new Dictionary<string, object?>(),
            State = new ArrayState(
                (int[])A.Clone(),
                sorted ?? [],
                pointers ?? new Dictionary<string, int>(),
                (marks ?? []).ToDictionary(kv => kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), kv => kv.Value),
                range, key, pass),
            Counters = new Dictionary<string, int>(Counters),
            Narration = narration,
            Predictable = predictable,
        });
    }

    public void Count(string name) => Counters[name] = Counters.GetValueOrDefault(name) + 1;
}
