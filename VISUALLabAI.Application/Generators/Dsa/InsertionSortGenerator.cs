using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>
/// Insertion Sort (SRS §3.2.1). Steps: start → per i: pick → (compare → shift)* [→ compare] → insert → done.
/// The key's slot is drawn as a dashed "hole" while larger values shift right.
/// Input: <c>{ "array": [12, 11, 13, 5, 6] }</c>.
/// </summary>
public sealed class InsertionSortGenerator : IStepGenerator
{
    public const int MinLength = 2;
    public const int MaxLength = 10;

    public string TopicKey => "dsa.sorting.insertion";

    private const int LineKey = 2, LineWhile = 4, LineShift = 5, LineInsert = 7;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "for i ← 1 to n − 1",
                "  key ← A[i]",
                "  j ← i − 1",
                "  while j ≥ 0 and A[j] > key",
                "    A[j + 1] ← A[j]",
                "    j ← j − 1",
                "  A[j + 1] ← key",
            ],
            ["java"] =
            [
                "for (int i = 1; i < n; i++) {",
                "  int key = a[i];",
                "  int j = i - 1;",
                "  while (j >= 0 && a[j] > key) {",
                "    a[j + 1] = a[j];",
                "    j--; }",
                "  a[j + 1] = key; }",
            ],
            ["csharp"] =
            [
                "for (int i = 1; i < n; i++) {",
                "  int key = a[i];",
                "  int j = i - 1;",
                "  while (j >= 0 && a[j] > key) {",
                "    a[j + 1] = a[j];",
                "    j--; }",
                "  a[j + 1] = key; }",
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
        b.Counters["shifts"] = 0;

        Dictionary<string, object?> Vars(int? i, int? j, int? key) => new()
        {
            ["n"] = n,
            ["i"] = i,
            ["j"] = j,
            ["key"] = key,
            ["A[j]"] = j is { } jj && jj >= 0 ? a[jj] : null,
        };
        static Dictionary<string, int> Ptrs(int i, int j)
        {
            var p = new Dictionary<string, int> { ["i"] = i };
            if (j >= 0) p["j"] = j;
            return p;
        }

        b.Add("start", 0, "Ready. The first value on its own is a sorted part; each step inserts the next value into it.",
            sorted: [0], variables: Vars(null, null, null));

        for (var i = 1; i < n; i++)
        {
            var key = a[i];
            var j = i - 1;
            var sortedPart = ArrayInput.Span(0, i - 1);
            b.Add("pick", LineKey, $"Take key = {key} from index {i}. Its slot is now free.",
                targets: [i], sorted: sortedPart, pointers: Ptrs(i, j), marks: new() { [i] = "hole" },
                variables: Vars(i, j, key), key: key, pass: i);

            var hole = i;
            while (j >= 0)
            {
                b.Count("comparisons");
                var bigger = a[j] > key;
                b.Add("compare", LineWhile,
                    $"Compare A[{j}] = {a[j]} with key {key}. " +
                    (bigger ? $"{a[j]} > {key}, so {a[j]} shifts right." : $"{a[j]} ≤ {key}, so the key goes after it."),
                    // Once something has shifted into index i, the ordered part reaches i (minus the hole).
                    targets: [j], sorted: Without(hole == i ? sortedPart : ArrayInput.Span(0, i), hole),
                    pointers: Ptrs(i, j), marks: new() { [hole] = "hole" },
                    variables: Vars(i, j, key), key: key, pass: i, predictable: true);
                if (!bigger) break;

                a[j + 1] = a[j];
                b.Count("shifts");
                hole = j;
                b.Add("shift", LineShift, $"Shift {a[j + 1]} from index {j} to index {j + 1}.",
                    targets: [j, j + 1], sorted: Without(ArrayInput.Span(0, i), hole), pointers: Ptrs(i, j),
                    marks: new() { [hole] = "hole" }, variables: Vars(i, j, key), key: key, pass: i);
                j--;
            }

            a[j + 1] = key;
            b.Add("insert", LineInsert,
                j + 1 == i
                    ? $"Key {key} stays at index {i}. Indices 0 to {i} are now in order."
                    : $"Insert key {key} at index {j + 1}. Indices 0 to {i} are now in order.",
                targets: [j + 1], sorted: ArrayInput.Span(0, i), pointers: Ptrs(i, j),
                variables: Vars(i, j, key), pass: i);
        }

        b.Add("done", 0,
            $"Done. Sorted in {b.Counters["comparisons"]} comparisons and {b.Counters["shifts"]} shifts.",
            sorted: ArrayInput.Span(0, n - 1), variables: Vars(null, null, null), pass: Math.Max(n - 1, 0));
        return b.Steps;
    }

    private static int[] Without(int[] indices, int skip) => indices.Where(x => x != skip).ToArray();
}
