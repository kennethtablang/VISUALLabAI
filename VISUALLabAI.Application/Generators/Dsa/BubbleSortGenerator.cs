using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>Snapshot drawn by the bar-array renderer.</summary>
/// <param name="Array">Values in their current order.</param>
/// <param name="SortedFrom">Indices &gt;= this are in their final position.</param>
/// <param name="Pass">1-based pass number; 0 before the first pass.</param>
public sealed record BarArrayState(int[] Array, int SortedFrom, int Pass);

/// <summary>
/// Bubble Sort (SRS §3.2.1). Steps: start → (compare [→ swap])* → markSorted per pass → done.
/// Input: <c>{ "array": [5, 2, 8, 1, 9, 3] }</c>.
/// </summary>
public sealed class BubbleSortGenerator : IStepGenerator
{
    public const int MinLength = 2;
    public const int MaxLength = 8;   // design: 56 px bars; widen the renderer before raising toward NFR-PERF-04's 32
    public const int MinValue = 1;
    public const int MaxValue = 99;

    public string TopicKey => "dsa.sorting.bubble";

    // Line numbers (1-based) shared by every listing below.
    private const int LineCompare = 3, LineSwap = 4, LineInPlace = 5;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "for i ← 0 to n − 2",
                "  for j ← 0 to n − 2 − i",
                "    if A[j] > A[j + 1]",
                "      swap(A[j], A[j + 1])",
                "  A[n − 1 − i] is in place",
            ],
            ["java"] =
            [
                "for (int i = 0; i < n - 1; i++) {",
                "  for (int j = 0; j < n - 1 - i; j++) {",
                "    if (a[j] > a[j + 1]) {",
                "      int t = a[j]; a[j] = a[j + 1]; a[j + 1] = t;",
                "  } // a[n-1-i] is in place",
            ],
            ["csharp"] =
            [
                "for (int i = 0; i < n - 1; i++) {",
                "  for (int j = 0; j < n - 1 - i; j++) {",
                "    if (a[j] > a[j + 1])",
                "      (a[j], a[j + 1]) = (a[j + 1], a[j]);",
                "  } // a[n-1-i] is in place",
            ],
        };

    public ValidationResult Validate(JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object ||
            !input.TryGetProperty("array", out var array) ||
            array.ValueKind != JsonValueKind.Array)
        {
            return ValidationResult.Fail("Input must be a list of numbers.");
        }

        var count = array.GetArrayLength();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out _))
                return ValidationResult.Fail("Use whole numbers only, separated by commas.");
        }

        if (count < MinLength || count > MaxLength)
            return ValidationResult.Fail($"Enter between {MinLength} and {MaxLength} numbers.");

        if (array.EnumerateArray().Any(v => v.GetInt32() is < MinValue or > MaxValue))
            return ValidationResult.Fail($"Values must be from {MinValue} to {MaxValue}.");

        return ValidationResult.Ok;
    }

    public StepSequence Generate(JsonElement input)
    {
        var a = input.GetProperty("array").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        return new StepSequence
        {
            TopicKey = TopicKey,
            InputHash = InputHash.Of(TopicKey, input),
            Steps = BuildSteps(a),
            Code = Code,
        };
    }

    /// <summary>Pure algorithm; public so tests can drive it without JSON.</summary>
    public static List<Step> BuildSteps(int[] input)
    {
        var a = (int[])input.Clone();
        var n = a.Length;
        var steps = new List<Step>();
        int comps = 0, swaps = 0;

        void Add(string action, int[] targets, int line, int? i, int? j, int sortedFrom, int pass,
                 string narration, bool predictable = false)
        {
            steps.Add(new Step
            {
                Index = steps.Count,
                Action = action,
                Targets = targets,
                CodeLine = line,
                Variables = new Dictionary<string, object?>
                {
                    ["n"] = n,
                    ["i"] = i,
                    ["j"] = j,
                    ["A[j]"] = j is { } jj ? a[jj] : null,
                    ["A[j+1]"] = j is { } jk ? a[jk + 1] : null,
                },
                State = new BarArrayState((int[])a.Clone(), sortedFrom, pass),
                Counters = new Dictionary<string, int> { ["comparisons"] = comps, ["swaps"] = swaps },
                Narration = narration,
                Predictable = predictable,
            });
        }

        Add("start", [], 0, null, null, n, 0, "Ready. Press Play or Next to start the first pass.");

        for (var i = 0; i < n - 1; i++)
        {
            for (var j = 0; j < n - 1 - i; j++)
            {
                comps++;
                int x = a[j], y = a[j + 1];
                var willSwap = x > y;
                Add("compare", [j, j + 1], LineCompare, i, j, n - i, i + 1,
                    $"Compare A[{j}] = {x} and A[{j + 1}] = {y}. " +
                    (willSwap ? $"{x} > {y}, so they will be swapped." : $"{x} ≤ {y}, so no swap is needed."),
                    predictable: true);

                if (willSwap)
                {
                    (a[j], a[j + 1]) = (a[j + 1], a[j]);
                    swaps++;
                    Add("swap", [j, j + 1], LineSwap, i, j, n - i, i + 1,
                        $"Swap: {x} moves right to index {j + 1}, and {y} moves left to index {j}.");
                }
            }

            Add("markSorted", [n - 1 - i], LineInPlace, i, null, n - 1 - i, i + 1,
                $"End of pass {i + 1}: {a[n - 1 - i]} is now in its final position.");
        }

        Add("done", [], 0, null, null, 0, Math.Max(n - 1, 0),
            $"Done. Sorted in {comps} comparisons and {swaps} swaps.");

        return steps;
    }
}
