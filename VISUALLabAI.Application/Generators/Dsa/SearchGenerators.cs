using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>
/// Linear Search (SRS §3.2.1). Steps: start → compare* → found | notFound.
/// Input: <c>{ "array": [7, 3, 9, 1, 5], "target": 9 }</c>.
/// </summary>
public sealed class LinearSearchGenerator : IStepGenerator
{
    public const int MinLength = 1;
    public const int MaxLength = 12;

    public string TopicKey => "dsa.searching.linear";

    private const int LineCompare = 2, LineFound = 3, LineNotFound = 4;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "for i ← 0 to n − 1",
                "  if A[i] = target",
                "    return i",
                "return −1   // not found",
            ],
            ["java"] =
            [
                "for (int i = 0; i < n; i++)",
                "  if (a[i] == target)",
                "    return i;",
                "return -1;",
            ],
            ["csharp"] =
            [
                "for (int i = 0; i < n; i++)",
                "  if (a[i] == target)",
                "    return i;",
                "return -1;",
            ],
        };

    public ValidationResult Validate(JsonElement input) =>
        ArrayInput.Validate(input, MinLength, MaxLength, needsTarget: true);

    public StepSequence Generate(JsonElement input) => new()
    {
        TopicKey = TopicKey,
        InputHash = InputHash.Of(TopicKey, input),
        Steps = BuildSteps(ArrayInput.Values(input), ArrayInput.Target(input)),
        Code = Code,
    };

    public static List<Step> BuildSteps(int[] input, int target)
    {
        var b = new ArrayStepBuilder((int[])input.Clone());
        var a = b.A;
        var n = a.Length;
        b.Counters["comparisons"] = 0;

        Dictionary<string, object?> Vars(int? i) => new()
        {
            ["n"] = n,
            ["target"] = target,
            ["i"] = i,
            ["A[i]"] = i is { } ii ? a[ii] : null,
        };
        static Dictionary<int, string> Visited(int upTo) =>
            Enumerable.Range(0, Math.Max(upTo, 0)).ToDictionary(x => x, _ => "visited");

        b.Add("start", 0, $"Find {target}. Check each value from left to right until it turns up.",
            variables: Vars(null), key: target);

        for (var i = 0; i < n; i++)
        {
            b.Count("comparisons");
            var hit = a[i] == target;
            b.Add("compare", LineCompare,
                $"Is A[{i}] = {a[i]} equal to {target}? " + (hit ? "Yes." : "No, move on."),
                targets: [i], pointers: new() { ["i"] = i }, marks: Visited(i), variables: Vars(i),
                key: target, predictable: true);

            if (hit)
            {
                var marks = Visited(i);
                marks[i] = "found";
                b.Add("found", LineFound,
                    $"Found {target} at index {i} after {b.Counters["comparisons"]} comparison{(i == 0 ? "" : "s")}.",
                    targets: [i], pointers: new() { ["i"] = i }, marks: marks, variables: Vars(i), key: target);
                return b.Steps;
            }
        }

        b.Add("notFound", LineNotFound,
            $"{target} is not in the list. All {n} values were checked, so the answer is −1.",
            marks: Visited(n), variables: Vars(null), key: target);
        return b.Steps;
    }
}

/// <summary>
/// Binary Search (SRS §3.2.1). Steps: start → (mid → compare → narrow)* → found | notFound.
/// The list must be sorted. Input: <c>{ "array": [2, 5, 8, 12, 16, 23, 38, 56, 72, 91], "target": 23 }</c>.
/// </summary>
public sealed class BinarySearchGenerator : IStepGenerator
{
    public const int MinLength = 1;
    public const int MaxLength = 15;

    public string TopicKey => "dsa.searching.binary";

    private const int LineInit = 1, LineMid = 3, LineFound = 4, LineGoRight = 5, LineGoLeft = 6, LineNotFound = 7;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "lo ← 0, hi ← n − 1",
                "while lo ≤ hi",
                "  mid ← ⌊(lo + hi) / 2⌋",
                "  if A[mid] = target: return mid",
                "  else if A[mid] < target: lo ← mid + 1",
                "  else: hi ← mid − 1",
                "return −1   // not found",
            ],
            ["java"] =
            [
                "int lo = 0, hi = n - 1;",
                "while (lo <= hi) {",
                "  int mid = lo + (hi - lo) / 2;",
                "  if (a[mid] == target) return mid;",
                "  else if (a[mid] < target) lo = mid + 1;",
                "  else hi = mid - 1; }",
                "return -1;",
            ],
            ["csharp"] =
            [
                "int lo = 0, hi = n - 1;",
                "while (lo <= hi) {",
                "  int mid = lo + (hi - lo) / 2;",
                "  if (a[mid] == target) return mid;",
                "  else if (a[mid] < target) lo = mid + 1;",
                "  else hi = mid - 1; }",
                "return -1;",
            ],
        };

    public ValidationResult Validate(JsonElement input) =>
        ArrayInput.Validate(input, MinLength, MaxLength, needsTarget: true, mustBeSorted: true);

    public StepSequence Generate(JsonElement input) => new()
    {
        TopicKey = TopicKey,
        InputHash = InputHash.Of(TopicKey, input),
        Steps = BuildSteps(ArrayInput.Values(input), ArrayInput.Target(input)),
        Code = Code,
    };

    public static List<Step> BuildSteps(int[] input, int target)
    {
        var b = new ArrayStepBuilder((int[])input.Clone());
        var a = b.A;
        var n = a.Length;
        b.Counters["comparisons"] = 0;
        b.Counters["halvings"] = 0;

        Dictionary<string, object?> Vars(int lo, int hi, int? mid) => new()
        {
            ["n"] = n,
            ["target"] = target,
            ["lo"] = lo,
            ["hi"] = hi,
            ["mid"] = mid,
            ["A[mid]"] = mid is { } m ? a[m] : null,
        };
        static Dictionary<string, int> Ptrs(int lo, int hi, int? mid)
        {
            var p = new Dictionary<string, int> { ["lo"] = lo, ["hi"] = hi };
            if (mid is { } m) p["mid"] = m;
            return p;
        }

        int lo = 0, hi = n - 1;
        b.Add("start", LineInit,
            $"Find {target} in a sorted list. Search the whole list first: lo = 0, hi = {hi}.",
            pointers: Ptrs(lo, hi, null), range: [lo, hi], variables: Vars(lo, hi, null), key: target);

        while (lo <= hi)
        {
            var mid = lo + (hi - lo) / 2;
            b.Add("mid", LineMid, $"Middle of {lo}..{hi} is index {mid}, holding {a[mid]}.",
                targets: [mid], pointers: Ptrs(lo, hi, mid), range: [lo, hi], variables: Vars(lo, hi, mid),
                key: target);

            b.Count("comparisons");
            if (a[mid] == target)
            {
                b.Add("found", LineFound,
                    $"A[{mid}] = {target}. Found it after {b.Counters["comparisons"]} comparison{(b.Counters["comparisons"] == 1 ? "" : "s")}.",
                    targets: [mid], pointers: Ptrs(lo, hi, mid), marks: new() { [mid] = "found" }, range: [lo, hi],
                    variables: Vars(lo, hi, mid), key: target);
                return b.Steps;
            }

            b.Count("halvings");
            if (a[mid] < target)
            {
                var oldLo = lo;
                lo = mid + 1;
                b.Add("goRight", LineGoRight,
                    $"{a[mid]} < {target}, so {target} can only be to the right. Drop indices {oldLo}..{mid}: lo = {lo}.",
                    targets: [mid], pointers: Ptrs(lo, hi, null), range: lo <= hi ? [lo, hi] : [], variables: Vars(lo, hi, mid),
                    key: target, predictable: true);
            }
            else
            {
                var oldHi = hi;
                hi = mid - 1;
                b.Add("goLeft", LineGoLeft,
                    $"{a[mid]} > {target}, so {target} can only be to the left. Drop indices {mid}..{oldHi}: hi = {hi}.",
                    targets: [mid], pointers: Ptrs(lo, hi, null), range: lo <= hi ? [lo, hi] : [], variables: Vars(lo, hi, mid),
                    key: target, predictable: true);
            }
        }

        b.Add("notFound", LineNotFound,
            $"lo ({lo}) passed hi ({hi}), so nothing is left to search. {target} is not in the list: return −1.",
            pointers: Ptrs(lo, hi, null), range: [], variables: Vars(lo, hi, null), key: target);
        return b.Steps;
    }
}
