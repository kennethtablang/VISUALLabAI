using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>
/// Selection Sort (SRS §3.2.1). Steps: start → per pass: select → (compare [→ newMin])* → swap|noSwap →
/// markSorted → done. Input: <c>{ "array": [29, 10, 14, 37, 13] }</c>.
/// </summary>
public sealed class SelectionSortGenerator : IStepGenerator
{
    public const int MinLength = 2;
    public const int MaxLength = 10;

    public string TopicKey => "dsa.sorting.selection";

    private const int LineMinInit = 2, LineCompare = 4, LineNewMin = 5, LineSwap = 6, LineInPlace = 7;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "for i ← 0 to n − 2",
                "  min ← i",
                "  for j ← i + 1 to n − 1",
                "    if A[j] < A[min]",
                "      min ← j",
                "  swap(A[i], A[min])",
                "  A[i] is in place",
            ],
            ["java"] =
            [
                "for (int i = 0; i < n - 1; i++) {",
                "  int min = i;",
                "  for (int j = i + 1; j < n; j++) {",
                "    if (a[j] < a[min])",
                "      min = j;",
                "  int t = a[i]; a[i] = a[min]; a[min] = t;",
                "} // a[i] is in place",
            ],
            ["csharp"] =
            [
                "for (int i = 0; i < n - 1; i++) {",
                "  int min = i;",
                "  for (int j = i + 1; j < n; j++) {",
                "    if (a[j] < a[min])",
                "      min = j;",
                "  (a[i], a[min]) = (a[min], a[i]);",
                "} // a[i] is in place",
            ],
        };

    public ValidationResult Validate(JsonElement input) => ArrayInput.Validate(input, MinLength, MaxLength);

    public StepSequence Generate(JsonElement input) => new()
    {
        TopicKey = TopicKey,
        InputHash = InputHash.Of(TopicKey, input),
        Steps = BuildSteps(ArrayInput.Values(input)),
        Code = Code,
    };

    public static List<Step> BuildSteps(int[] input)
    {
        var b = new ArrayStepBuilder((int[])input.Clone());
        var a = b.A;
        var n = a.Length;
        b.Counters["comparisons"] = 0;
        b.Counters["swaps"] = 0;

        Dictionary<string, object?> Vars(int? i, int? j, int? min) => new()
        {
            ["n"] = n,
            ["i"] = i,
            ["j"] = j,
            ["min"] = min,
            ["A[min]"] = min is { } m ? a[m] : null,
        };
        static Dictionary<string, int> Ptrs(int i, int? j, int min)
        {
            var p = new Dictionary<string, int> { ["i"] = i, ["min"] = min };
            if (j is { } jj) p["j"] = jj;
            return p;
        }

        b.Add("start", 0, "Ready. Each pass finds the smallest remaining value and moves it to the front.",
            variables: Vars(null, null, null));

        for (var i = 0; i < n - 1; i++)
        {
            var sorted = ArrayInput.Span(0, i - 1);
            var min = i;
            b.Add("select", LineMinInit, $"Pass {i + 1}: assume A[{i}] = {a[i]} is the smallest so far.",
                targets: [i], sorted: sorted, pointers: Ptrs(i, null, min), marks: new() { [min] = "min" },
                variables: Vars(i, null, min), pass: i + 1);

            for (var j = i + 1; j < n; j++)
            {
                b.Count("comparisons");
                var smaller = a[j] < a[min];
                b.Add("compare", LineCompare,
                    $"Compare A[{j}] = {a[j]} with the smallest so far, A[{min}] = {a[min]}. " +
                    (smaller ? $"{a[j]} is smaller." : $"{a[j]} is not smaller."),
                    targets: [j, min], sorted: sorted, pointers: Ptrs(i, j, min), marks: new() { [min] = "min" },
                    variables: Vars(i, j, min), pass: i + 1, predictable: true);

                if (smaller)
                {
                    min = j;
                    b.Add("newMin", LineNewMin, $"New smallest: {a[min]} at index {min}.",
                        targets: [min], sorted: sorted, pointers: Ptrs(i, j, min), marks: new() { [min] = "min" },
                        variables: Vars(i, j, min), pass: i + 1);
                }
            }

            if (min != i)
            {
                int x = a[i], y = a[min];
                (a[i], a[min]) = (a[min], a[i]);
                b.Count("swaps");
                b.Add("swap", LineSwap, $"Swap: {y} moves to index {i}, and {x} moves to index {min}.",
                    targets: [i, min], sorted: sorted, pointers: Ptrs(i, null, min),
                    variables: Vars(i, null, min), pass: i + 1);
            }
            else
            {
                b.Add("noSwap", LineSwap, $"{a[i]} is already the smallest, so it stays at index {i}.",
                    targets: [i], sorted: sorted, pointers: Ptrs(i, null, min),
                    variables: Vars(i, null, min), pass: i + 1);
            }

            b.Add("markSorted", LineInPlace, $"End of pass {i + 1}: {a[i]} is now in its final position.",
                targets: [i], sorted: ArrayInput.Span(0, i), variables: Vars(i, null, null), pass: i + 1);
        }

        b.Add("done", 0,
            $"Done. Sorted in {b.Counters["comparisons"]} comparisons and {b.Counters["swaps"]} swaps.",
            sorted: ArrayInput.Span(0, n - 1), variables: Vars(null, null, null), pass: Math.Max(n - 1, 0));
        return b.Steps;
    }
}
