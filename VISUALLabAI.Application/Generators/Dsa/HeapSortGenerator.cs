using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>
/// Heap Sort (SRS §3.2.1): build a max-heap in place, then repeatedly swap the root (the largest value) to the end
/// and sift the new root down. The heap occupies A[0..heapSize−1]; <c>variables.heapSize</c> tells the client
/// how much of the array to draw as a tree. Input: <c>{ "array": [4, 10, 3, 5, 1] }</c>.
/// </summary>
public sealed class HeapSortGenerator : IStepGenerator
{
    public const int MinLength = 2;
    public const int MaxLength = 10;

    public string TopicKey => "dsa.sorting.heap";

    private const int LBuild = 1, LExtractLoop = 2, LExtractSwap = 3, LExtractSift = 4,
        LSiftStart = 5, LLeft = 6, LRight = 7, LSiftSwap = 8;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "for i ← n/2 − 1 down to 0: siftDown(A, i, n)        (build a max-heap)",
                "for end ← n − 1 down to 1:",
                "  swap A[0], A[end]      (the largest goes to its final place)",
                "  siftDown(A, 0, end)    (repair the smaller heap)",
                "siftDown(A, i, size): largest ← i; l ← 2i + 1; r ← 2i + 2",
                "  if l < size and A[l] > A[largest]: largest ← l",
                "  if r < size and A[r] > A[largest]: largest ← r",
                "  if largest ≠ i: swap A[i], A[largest]; siftDown(A, largest, size)",
            ],
            ["java"] =
            [
                "for (int i = n / 2 - 1; i >= 0; i--) siftDown(a, i, n);",
                "for (int end = n - 1; end > 0; end--) {",
                "  swap(a, 0, end);",
                "  siftDown(a, 0, end); }",
                "void siftDown(int[] a, int i, int size) { int largest = i, l = 2 * i + 1, r = 2 * i + 2;",
                "  if (l < size && a[l] > a[largest]) largest = l;",
                "  if (r < size && a[r] > a[largest]) largest = r;",
                "  if (largest != i) { swap(a, i, largest); siftDown(a, largest, size); } }",
            ],
            ["csharp"] =
            [
                "for (int i = n / 2 - 1; i >= 0; i--) SiftDown(a, i, n);",
                "for (int end = n - 1; end > 0; end--) {",
                "  (a[0], a[end]) = (a[end], a[0]);",
                "  SiftDown(a, 0, end); }",
                "void SiftDown(int[] a, int i, int size) { int largest = i, l = 2 * i + 1, r = 2 * i + 2;",
                "  if (l < size && a[l] > a[largest]) largest = l;",
                "  if (r < size && a[r] > a[largest]) largest = r;",
                "  if (largest != i) { (a[i], a[largest]) = (a[largest], a[i]); SiftDown(a, largest, size); } }",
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
        var heapSize = n;
        var sorted = new List<int>();
        var phase = "build";
        b.Counters["comparisons"] = 0;
        b.Counters["swaps"] = 0;

        Dictionary<string, object?> Vars(int? i = null, int? largest = null) => new()
        {
            ["i"] = i,
            ["largest"] = largest,
            ["heapSize"] = heapSize,
            ["phase"] = phase,
        };

        b.Add("start", 0,
            "Heap sort first rearranges the array into a max-heap: every parent is at least as large as its children " +
            "(the children of index i are 2i + 1 and 2i + 2). The array and the tree above it are the same data.",
            variables: Vars());

        for (var i = n / 2 - 1; i >= 0; i--)
        {
            b.Add("heapify", LBuild, $"Build the heap from the bottom up: sift down index {i} (value {a[i]}). Leaves are already heaps.",
                targets: [i], pointers: new() { ["i"] = i }, variables: Vars(i));
            SiftDown(i);
        }

        phase = "extract";
        b.Add("heapBuilt", LExtractLoop, $"The array is now a max-heap, so the largest value ({a[0]}) is at the root.",
            pointers: new() { ["root"] = 0 }, marks: new() { [0] = "min" }, variables: Vars());

        for (var end = n - 1; end > 0; end--)
        {
            (a[0], a[end]) = (a[end], a[0]);
            b.Count("swaps");
            sorted.Add(end);
            heapSize = end;
            b.Add("swap", LExtractSwap, $"Swap the root with A[{end}]: {a[end]} is the largest left, so it is now in its final place.",
                targets: [0, end], sorted: [.. sorted], pointers: new() { ["end"] = end }, variables: Vars());
            if (end > 1)
            {
                b.Add("heapify", LExtractSift, $"The new root ({a[0]}) may be too small for its place. Sift it down in a heap of {heapSize}.",
                    targets: [0], sorted: [.. sorted], pointers: new() { ["i"] = 0 }, variables: Vars(0));
                SiftDown(0);
            }
        }

        sorted.Add(0);
        heapSize = 0;
        b.Add("done", 0, $"Sorted: {string.Join(", ", a)}. O(n log n) in every case, and no extra array needed.",
            sorted: [.. sorted], variables: Vars());
        return b.Steps;

        void SiftDown(int i)
        {
            while (true)
            {
                var largest = i;
                var l = 2 * i + 1;
                var r = 2 * i + 2;
                if (l < heapSize)
                {
                    b.Count("comparisons");
                    var bigger = a[l] > a[largest];
                    b.Add("compare", LLeft, $"Left child A[{l}] = {a[l]} vs A[{largest}] = {a[largest]}: " +
                            (bigger ? $"{a[l]} is larger." : $"{a[largest]} stays the largest."),
                        targets: [largest, l], sorted: [.. sorted], pointers: new() { ["i"] = i, ["l"] = l },
                        variables: Vars(i, bigger ? l : largest), predictable: true);
                    if (bigger) largest = l;
                }
                if (r < heapSize)
                {
                    b.Count("comparisons");
                    var bigger = a[r] > a[largest];
                    b.Add("compare", LRight, $"Right child A[{r}] = {a[r]} vs A[{largest}] = {a[largest]}: " +
                            (bigger ? $"{a[r]} is larger." : $"{a[largest]} stays the largest."),
                        targets: [largest, r], sorted: [.. sorted], pointers: new() { ["i"] = i, ["r"] = r },
                        variables: Vars(i, bigger ? r : largest), predictable: true);
                    if (bigger) largest = r;
                }

                if (largest == i)
                {
                    b.Add("settled", LSiftStart, l < heapSize
                            ? $"{a[i]} is at least as large as its children: this part of the heap is in order."
                            : $"Index {i} has no children in the heap, so there is nothing to do.",
                        sorted: [.. sorted], pointers: new() { ["i"] = i }, variables: Vars(i, i), predictable: true);
                    return;
                }

                (a[i], a[largest]) = (a[largest], a[i]);
                b.Count("swaps");
                b.Add("swap", LSiftSwap, $"Swap A[{i}] and A[{largest}] so the larger value ({a[i]}) moves up; keep sifting {a[largest]} down.",
                    targets: [i, largest], sorted: [.. sorted], pointers: new() { ["i"] = largest }, variables: Vars(largest, largest));
                i = largest;
            }
        }
    }
}
