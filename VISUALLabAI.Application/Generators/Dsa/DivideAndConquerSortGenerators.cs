using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>The two halves being merged, drawn as a strip above the bars.</summary>
/// <param name="Left">Copy of A[lo..mid].</param>
/// <param name="Right">Copy of A[mid+1..hi].</param>
/// <param name="I">Next index to take from <paramref name="Left"/>.</param>
/// <param name="J">Next index to take from <paramref name="Right"/>.</param>
public sealed record MergeHalves(int[] Left, int[] Right, int I, int J);

/// <summary>
/// Merge Sort, top-down (SRS §3.2.1). Steps: start → split* / (mergeStart → (compare → write)* → copyRest*)* → done.
/// The array is drawn as memory really holds it: merged values overwrite A[lo..k−1] one at a time.
/// Input: <c>{ "array": [38, 27, 43, 3, 9, 82, 10] }</c>.
/// </summary>
public sealed class MergeSortGenerator : IStepGenerator
{
    public const int MinLength = 2;
    public const int MaxLength = 10;

    public string TopicKey => "dsa.sorting.merge";

    private const int LineSplit = 3, LineCopy = 4, LineCompare = 6, LineWrite = 7, LineRest = 8;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "mergeSort(A, lo, hi)",
                "  if lo ≥ hi: return",
                "  mid ← ⌊(lo + hi) / 2⌋; sort lo..mid; sort mid+1..hi",
                "  L ← A[lo..mid],  R ← A[mid+1..hi]",
                "  i ← 0, j ← 0, k ← lo",
                "  while i < |L| and j < |R|: if L[i] ≤ R[j]",
                "    A[k++] ← L[i++]   else A[k++] ← R[j++]",
                "  copy what is left of L or R into A",
            ],
            ["java"] =
            [
                "void mergeSort(int[] a, int lo, int hi) {",
                "  if (lo >= hi) return;",
                "  int mid = (lo + hi) / 2; mergeSort(a, lo, mid); mergeSort(a, mid + 1, hi);",
                "  int[] L = Arrays.copyOfRange(a, lo, mid + 1), R = Arrays.copyOfRange(a, mid + 1, hi + 1);",
                "  int i = 0, j = 0, k = lo;",
                "  while (i < L.length && j < R.length) {",
                "    a[k++] = (L[i] <= R[j]) ? L[i++] : R[j++]; }",
                "  while (i < L.length) a[k++] = L[i++]; while (j < R.length) a[k++] = R[j++]; }",
            ],
            ["csharp"] =
            [
                "void MergeSort(int[] a, int lo, int hi) {",
                "  if (lo >= hi) return;",
                "  int mid = (lo + hi) / 2; MergeSort(a, lo, mid); MergeSort(a, mid + 1, hi);",
                "  int[] L = a[lo..(mid + 1)], R = a[(mid + 1)..(hi + 1)];",
                "  int i = 0, j = 0, k = lo;",
                "  while (i < L.Length && j < R.Length) {",
                "    a[k++] = (L[i] <= R[j]) ? L[i++] : R[j++]; }",
                "  while (i < L.Length) a[k++] = L[i++]; while (j < R.Length) a[k++] = R[j++]; }",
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
        var a = (int[])input.Clone();
        var n = a.Length;
        var steps = new List<Step>();
        var counters = new Dictionary<string, int> { ["comparisons"] = 0, ["writes"] = 0 };
        var depth = 0;

        void Add(string action, int line, string narration, int[]? range = null, IReadOnlyList<int>? targets = null,
            Dictionary<int, string>? marks = null, MergeHalves? halves = null, Dictionary<string, int>? pointers = null,
            Dictionary<string, object?>? vars = null, int[]? sorted = null, bool predictable = false)
        {
            steps.Add(new Step
            {
                Index = steps.Count,
                Action = action,
                Targets = targets ?? [],
                CodeLine = line,
                Variables = vars ?? new Dictionary<string, object?> { ["n"] = n },
                State = new MergeState(
                    (int[])a.Clone(), sorted ?? [], pointers ?? new Dictionary<string, int>(),
                    (marks ?? []).ToDictionary(kv => kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), kv => kv.Value),
                    range, halves, depth),
                Counters = new Dictionary<string, int>(counters),
                Narration = narration,
                Predictable = predictable,
            });
        }

        Add("start", 0, "Ready. Merge sort splits the list in half until each piece has one value, then merges the pieces back in order.");

        void Sort(int lo, int hi)
        {
            if (lo >= hi) return;
            var mid = (lo + hi) / 2;
            depth++;
            Add("split", LineSplit,
                $"Split {lo}..{hi} into {lo}..{mid} and {mid + 1}..{hi}.",
                range: [lo, hi], pointers: new() { ["lo"] = lo, ["mid"] = mid, ["hi"] = hi },
                vars: new() { ["n"] = n, ["lo"] = lo, ["mid"] = mid, ["hi"] = hi });
            Sort(lo, mid);
            Sort(mid + 1, hi);
            Merge(lo, mid, hi);
            depth--;
        }

        void Merge(int lo, int mid, int hi)
        {
            var left = a[lo..(mid + 1)];
            var right = a[(mid + 1)..(hi + 1)];
            int i = 0, j = 0, k = lo;

            Dictionary<int, string> Written() => Enumerable.Range(lo, k - lo).ToDictionary(x => x, _ => "written");
            Dictionary<string, object?> Vars() => new()
            {
                ["lo"] = lo, ["mid"] = mid, ["hi"] = hi, ["k"] = k,
                ["L[i]"] = i < left.Length ? left[i] : null,
                ["R[j]"] = j < right.Length ? right[j] : null,
            };

            Add("mergeStart", LineCopy,
                $"Merge the sorted halves [{string.Join(", ", left)}] and [{string.Join(", ", right)}] back into {lo}..{hi}.",
                range: [lo, hi], halves: new(left, right, 0, 0), pointers: new() { ["k"] = k }, vars: Vars());

            while (i < left.Length && j < right.Length)
            {
                counters["comparisons"]++;
                var takeLeft = left[i] <= right[j];
                Add("compare", LineCompare,
                    $"Compare L[{i}] = {left[i]} with R[{j}] = {right[j]}. " +
                    (takeLeft ? $"{left[i]} ≤ {right[j]}, so take {left[i]} from the left half." : $"{right[j]} is smaller, so take it from the right half."),
                    range: [lo, hi], marks: Written(), halves: new(left, right, i, j), pointers: new() { ["k"] = k },
                    vars: Vars(), predictable: true);

                var value = takeLeft ? left[i++] : right[j++];
                a[k] = value;
                counters["writes"]++;
                k++;
                Add("write", LineWrite, $"Write {value} to A[{k - 1}].",
                    range: [lo, hi], targets: [k - 1], marks: Written(), halves: new(left, right, i, j),
                    pointers: new() { ["k"] = k - 1 }, vars: Vars());
            }

            while (i < left.Length || j < right.Length)
            {
                var fromLeft = i < left.Length;
                var value = fromLeft ? left[i++] : right[j++];
                a[k] = value;
                counters["writes"]++;
                k++;
                Add("copyRest", LineRest,
                    $"The {(fromLeft ? "right" : "left")} half is used up, so copy {value} from the {(fromLeft ? "left" : "right")} half to A[{k - 1}].",
                    range: [lo, hi], targets: [k - 1], marks: Written(), halves: new(left, right, i, j),
                    pointers: new() { ["k"] = k - 1 }, vars: Vars());
            }
        }

        Sort(0, n - 1);
        Add("done", 0,
            $"Done. Sorted with {counters["comparisons"]} comparisons and {counters["writes"]} writes.",
            sorted: ArrayInput.Span(0, n - 1));
        return steps;
    }
}

/// <summary>Array state plus the halves being merged and the current recursion depth.</summary>
public sealed record MergeState(
    int[] Array,
    int[] Sorted,
    IReadOnlyDictionary<string, int> Pointers,
    IReadOnlyDictionary<string, string> Marks,
    int[]? Range,
    MergeHalves? Halves,
    int Depth);

/// <summary>
/// Quick Sort with Lomuto partitioning, pivot = last value (SRS §3.2.1).
/// Steps: start → per partition: pivot → (compare [→ swap])* → place → done; one-value ranges are marked as placed.
/// Input: <c>{ "array": [10, 80, 30, 90, 40, 50, 70] }</c>.
/// </summary>
public sealed class QuickSortGenerator : IStepGenerator
{
    public const int MinLength = 2;
    public const int MaxLength = 10;

    public string TopicKey => "dsa.sorting.quick";

    private const int LineRecurse = 2, LinePivot = 5, LineCompare = 6, LineSwap = 7, LinePlace = 8;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "quickSort(A, lo, hi)",
                "  if lo < hi",
                "    p ← partition(A, lo, hi)",
                "    quickSort(A, lo, p − 1); quickSort(A, p + 1, hi)",
                "partition: pivot ← A[hi], i ← lo − 1",
                "  for j ← lo to hi − 1: if A[j] ≤ pivot",
                "    i ← i + 1; swap(A[i], A[j])",
                "  swap(A[i + 1], A[hi]); return i + 1",
            ],
            ["java"] =
            [
                "void quickSort(int[] a, int lo, int hi) {",
                "  if (lo < hi) {",
                "    int p = partition(a, lo, hi);",
                "    quickSort(a, lo, p - 1); quickSort(a, p + 1, hi); } }",
                "int partition(int[] a, int lo, int hi) { int pivot = a[hi], i = lo - 1;",
                "  for (int j = lo; j < hi; j++) if (a[j] <= pivot) {",
                "    i++; int t = a[i]; a[i] = a[j]; a[j] = t; }",
                "  int t = a[i + 1]; a[i + 1] = a[hi]; a[hi] = t; return i + 1; }",
            ],
            ["csharp"] =
            [
                "void QuickSort(int[] a, int lo, int hi) {",
                "  if (lo < hi) {",
                "    int p = Partition(a, lo, hi);",
                "    QuickSort(a, lo, p - 1); QuickSort(a, p + 1, hi); } }",
                "int Partition(int[] a, int lo, int hi) { int pivot = a[hi], i = lo - 1;",
                "  for (int j = lo; j < hi; j++) if (a[j] <= pivot) {",
                "    i++; (a[i], a[j]) = (a[j], a[i]); }",
                "  (a[i + 1], a[hi]) = (a[hi], a[i + 1]); return i + 1; }",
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
        var placed = new SortedSet<int>();
        b.Counters["comparisons"] = 0;
        b.Counters["swaps"] = 0;

        Dictionary<string, object?> Vars(int lo, int hi, int? pivot, int? i, int? j) => new()
        {
            ["lo"] = lo, ["hi"] = hi, ["pivot"] = pivot, ["i"] = i, ["j"] = j,
            ["A[j]"] = j is { } jj ? a[jj] : null,
        };
        static Dictionary<string, int> Ptrs(int i, int? j, int hi)
        {
            var p = new Dictionary<string, int> { ["pivot"] = hi };
            if (i >= 0) p["i"] = i;
            if (j is { } jj) p["j"] = jj;
            return p;
        }

        b.Add("start", 0, "Ready. Quick sort picks a pivot, moves smaller values to its left and larger ones to its right, then sorts each side.",
            variables: Vars(0, n - 1, null, null, null));

        void Sort(int lo, int hi)
        {
            if (lo > hi) return;
            if (lo == hi)
            {
                placed.Add(lo);
                b.Add("single", LineRecurse, $"Range {lo}..{hi} has one value ({a[lo]}), so it is already in place.",
                    targets: [lo], sorted: [.. placed], range: [lo, hi], variables: Vars(lo, hi, null, null, null));
                return;
            }

            var pivot = a[hi];
            var i = lo - 1;
            var pivotMark = new Dictionary<int, string> { [hi] = "pivot" };
            b.Add("pivot", LinePivot, $"Partition {lo}..{hi}. The pivot is the last value, {pivot}.",
                targets: [hi], sorted: [.. placed], pointers: Ptrs(i, null, hi), marks: pivotMark, range: [lo, hi],
                variables: Vars(lo, hi, pivot, i, null));

            for (var j = lo; j < hi; j++)
            {
                b.Count("comparisons");
                var small = a[j] <= pivot;
                b.Add("compare", LineCompare,
                    $"Is A[{j}] = {a[j]} ≤ pivot {pivot}? " + (small ? "Yes, it belongs on the left." : "No, it stays on the right."),
                    targets: [j], sorted: [.. placed], pointers: Ptrs(i, j, hi), marks: pivotMark, range: [lo, hi],
                    variables: Vars(lo, hi, pivot, i, j), predictable: true);
                if (!small) continue;

                i++;
                if (i != j)
                {
                    int x = a[i], y = a[j];
                    (a[i], a[j]) = (a[j], a[i]);
                    b.Count("swaps");
                    b.Add("swap", LineSwap, $"i moves to {i}. Swap {x} and {y} so {y} joins the left side.",
                        targets: [i, j], sorted: [.. placed], pointers: Ptrs(i, j, hi), marks: pivotMark, range: [lo, hi],
                        variables: Vars(lo, hi, pivot, i, j));
                }
                else
                {
                    b.Add("grow", LineSwap, $"i moves to {i}. {a[i]} is already on the left side, so nothing moves.",
                        targets: [i], sorted: [.. placed], pointers: Ptrs(i, j, hi), marks: pivotMark, range: [lo, hi],
                        variables: Vars(lo, hi, pivot, i, j));
                }
            }

            var p = i + 1;
            if (p != hi)
            {
                (a[p], a[hi]) = (a[hi], a[p]);
                b.Count("swaps");
            }
            placed.Add(p);
            b.Add("place", LinePlace,
                $"Put the pivot {pivot} at index {p}: everything left of it is ≤ {pivot}, everything right is bigger. It is in its final place.",
                targets: p != hi ? [p, hi] : [p], sorted: [.. placed], range: [lo, hi],
                variables: Vars(lo, hi, pivot, i, null));

            Sort(lo, p - 1);
            Sort(p + 1, hi);
        }

        Sort(0, n - 1);
        b.Add("done", 0,
            $"Done. Sorted with {b.Counters["comparisons"]} comparisons and {b.Counters["swaps"]} swaps.",
            sorted: ArrayInput.Span(0, n - 1), variables: Vars(0, n - 1, null, null, null));
        return b.Steps;
    }
}
