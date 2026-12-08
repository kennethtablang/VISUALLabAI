using System.Globalization;
using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>
/// Snapshot for the memory renderer: a fixed block of slots with byte addresses.
/// </summary>
/// <param name="Cells">All <c>capacity</c> slots; slots at or after <paramref name="Length"/> are unused (null).</param>
/// <param name="Length">How many slots hold elements.</param>
/// <param name="BaseAddress">Address of slot 0.</param>
/// <param name="ElementSize">Bytes per element (4 for an int).</param>
/// <param name="Marks">Slot → <c>active</c>, <c>written</c>, <c>shift</c>, <c>error</c>, <c>removing</c>.</param>
/// <param name="Formula">Address arithmetic being shown, e.g. <c>1000 + 2 × 4 = 1008</c>.</param>
/// <param name="Output">Results so far.</param>
/// <param name="CurrentOp">The operation being run.</param>
public sealed record ArrayMemoryState(
    IReadOnlyList<int?> Cells,
    int Length,
    int BaseAddress,
    int ElementSize,
    IReadOnlyDictionary<string, string> Marks,
    string? Formula,
    IReadOnlyList<string> Output,
    string? CurrentOp);

/// <summary>
/// Arrays and memory layout (SRS §3.2.1): elements sit side by side, so any index is one multiplication away,
/// but inserting or removing in the middle moves everything after it.
/// Input: <c>{ "capacity": 8, "initial": [12, 5, 8], "ops": [ { "op": "get", "index": 2 }, { "op": "insert", "value": 7, "index": 1 } ] }</c>.
/// </summary>
public sealed class ArrayMemoryGenerator : IStepGenerator
{
    public const int MinCapacity = 2, MaxCapacity = 10, MaxOps = 8;
    public const int BaseAddress = 1000, ElementSize = 4;

    public string TopicKey => "dsa.foundations.array";

    public static readonly IReadOnlyDictionary<string, OpShape> Shapes = new Dictionary<string, OpShape>
    {
        ["get"] = new(NeedsIndex: true),
        ["set"] = new(NeedsValue: true, NeedsIndex: true),
        ["insert"] = new(NeedsValue: true, NeedsIndex: true),
        ["removeAt"] = new(NeedsIndex: true),
    };

    private const int LAddr = 1, LGet = 2, LSet = 3, LInsCheck = 4, LInsShift = 5, LInsWrite = 6,
        LRemRead = 7, LRemShift = 8, LRemShrink = 9;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "address(i) = base + i × elementSize      (one multiply and add: O(1))",
                "get(i): if i ≥ length: error; return A[i]",
                "set(i, x): if i ≥ length: error; A[i] ← x",
                "insert(x, i): if length = capacity or i > length: error",
                "  for k ← length − 1 down to i: A[k + 1] ← A[k]   (shift right: O(n))",
                "  A[i] ← x; length ← length + 1",
                "removeAt(i): if i ≥ length: error; x ← A[i]",
                "  for k ← i to length − 2: A[k] ← A[k + 1]   (shift left: O(n))",
                "  length ← length − 1; return x",
            ],
            ["java"] =
            [
                "// the JVM finds a[i] at base + i * 4 for an int[]",
                "int get(int i) { if (i >= length) throw new IndexOutOfBoundsException(); return a[i]; }",
                "void set(int i, int x) { if (i >= length) throw new IndexOutOfBoundsException(); a[i] = x; }",
                "void insert(int x, int i) { if (length == a.length || i > length) throw new IllegalStateException();",
                "  for (int k = length - 1; k >= i; k--) a[k + 1] = a[k];",
                "  a[i] = x; length++; }",
                "int removeAt(int i) { if (i >= length) throw new IndexOutOfBoundsException(); int x = a[i];",
                "  for (int k = i; k < length - 1; k++) a[k] = a[k + 1];",
                "  length--; return x; }",
            ],
            ["csharp"] =
            [
                "// the CLR finds a[i] at base + i * sizeof(int)",
                "int Get(int i) { if (i >= length) throw new IndexOutOfRangeException(); return a[i]; }",
                "void Set(int i, int x) { if (i >= length) throw new IndexOutOfRangeException(); a[i] = x; }",
                "void Insert(int x, int i) { if (length == a.Length || i > length) throw new InvalidOperationException();",
                "  for (int k = length - 1; k >= i; k--) a[k + 1] = a[k];",
                "  a[i] = x; length++; }",
                "int RemoveAt(int i) { if (i >= length) throw new IndexOutOfRangeException(); var x = a[i];",
                "  for (int k = i; k < length - 1; k++) a[k] = a[k + 1];",
                "  length--; return x; }",
            ],
        };

    public ValidationResult Validate(JsonElement input)
    {
        var r = OpsInput.Validate(input, Shapes, MaxOps, out _);
        if (!r.IsValid) return r;
        if (OpsInput.Int(input, "capacity", MinCapacity, MaxCapacity) is not { } capacity)
            return ValidationResult.Fail($"Capacity must be from {MinCapacity} to {MaxCapacity}.");
        if (!input.TryGetProperty("initial", out var initial) || initial.ValueKind != JsonValueKind.Array)
            return ValidationResult.Fail("Start with a list of numbers (it may be empty).");
        if (initial.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out _)))
            return ValidationResult.Fail("Starting values must be whole numbers.");
        var start = initial.EnumerateArray().Select(e => e.GetInt32()).ToArray();
        if (start.Length > capacity) return ValidationResult.Fail($"{start.Length} starting values don't fit in a capacity of {capacity}.");
        return start.Any(v => v is < ArrayInput.MinValue or > ArrayInput.MaxValue)
            ? ValidationResult.Fail($"Values must be from {ArrayInput.MinValue} to {ArrayInput.MaxValue}.")
            : ValidationResult.Ok;
    }

    public StepSequence Generate(JsonElement input)
    {
        var r = Validate(input);
        if (!r.IsValid) throw new ArgumentException(r.Errors[0]);
        return new StepSequence
        {
            TopicKey = TopicKey,
            InputHash = InputHash.Of(TopicKey, input),
            Steps = BuildSteps(OpsInput.Int(input, "capacity", MinCapacity, MaxCapacity)!.Value,
                input.GetProperty("initial").EnumerateArray().Select(e => e.GetInt32()).ToArray(),
                OpsInput.Read(input, Shapes, MaxOps)),
            Code = Code,
        };
    }

    public static string Address(int i) => (BaseAddress + i * ElementSize).ToString(CultureInfo.InvariantCulture);

    private static string Formula(int i) => $"{BaseAddress} + {i} × {ElementSize} = {Address(i)}";

    public static List<Step> BuildSteps(int capacity, int[] initial, IReadOnlyList<Op> ops)
    {
        var cells = new int?[capacity];
        for (var i = 0; i < initial.Length; i++) cells[i] = initial[i];
        var length = initial.Length;
        var steps = new List<Step>();
        var output = new List<string>();
        var counters = new Dictionary<string, int> { ["length"] = length, ["accesses"] = 0, ["moves"] = 0 };
        string? currentOp = null;

        void Add(string action, int line, string narration, Dictionary<int, string>? marks = null, string? formula = null,
            int? i = null, int? x = null, bool predictable = false)
        {
            counters["length"] = length;
            steps.Add(new Step
            {
                Index = steps.Count,
                Action = action,
                Targets = i is { } t ? [t] : [],
                CodeLine = line,
                Variables = new Dictionary<string, object?>
                {
                    ["i"] = i,
                    ["x"] = x,
                    ["length"] = length,
                    ["capacity"] = capacity,
                    ["address"] = i is { } a && a < capacity ? BaseAddress + a * ElementSize : null,
                },
                State = new ArrayMemoryState((int?[])cells.Clone(), length, BaseAddress, ElementSize,
                    (marks ?? []).ToDictionary(kv => kv.Key.ToString(CultureInfo.InvariantCulture), kv => kv.Value),
                    formula, output.ToArray(), currentOp),
                Counters = new Dictionary<string, int>(counters),
                Narration = narration,
                Predictable = predictable,
            });
        }

        Add("start", 0,
            $"An int array with room for {capacity} elements in one contiguous block starting at address {BaseAddress}. " +
            $"Each int takes {ElementSize} bytes, so slot i is at {BaseAddress} + i × {ElementSize}. {length} slot{(length == 1 ? " is" : "s are")} in use.");

        foreach (var op in ops)
        {
            currentOp = op.ToString();
            var i = op.Index!.Value;
            switch (op.Name)
            {
                case "get":
                case "set":
                    if (i >= length)
                    {
                        output.Add("out of bounds");
                        Add("error", op.Name == "get" ? LGet : LSet,
                            $"{op.Name} {i}: index {i} is not below length {length}, so it is out of bounds. Java and C# throw an exception instead of reading whatever is there.",
                            marks: i < capacity ? new() { [i] = "error" } : null, i: i, predictable: true);
                        break;
                    }
                    counters["accesses"]++;
                    Add("address", LAddr, $"No searching needed: the address of slot {i} is computed directly.",
                        marks: new() { [i] = "active" }, formula: Formula(i), i: i);
                    if (op.Name == "get")
                    {
                        output.Add(cells[i]!.Value.ToString(CultureInfo.InvariantCulture));
                        Add("read", LGet, $"Read {cells[i]} from address {Address(i)}. One step, whatever the size: O(1).",
                            marks: new() { [i] = "active" }, formula: Formula(i), i: i, x: cells[i]);
                    }
                    else
                    {
                        var old = cells[i];
                        cells[i] = op.Value;
                        Add("write", LSet, $"Overwrite {old} with {op.Value} at address {Address(i)}. Also O(1).",
                            marks: new() { [i] = "written" }, formula: Formula(i), i: i, x: op.Value);
                    }
                    break;

                case "insert":
                    var x = op.Value!.Value;
                    if (length == capacity)
                    {
                        output.Add("full");
                        Add("error", LInsCheck,
                            $"insert {x} at {i}: all {capacity} slots are used. A fixed array can't grow; an ArrayList / List<T> would copy everything into a bigger block.",
                            i: i, x: x, predictable: true);
                        break;
                    }
                    if (i > length)
                    {
                        output.Add("out of bounds");
                        Add("error", LInsCheck, $"insert {x} at {i}: the position can be at most {length} (the end), so {i} would leave a gap.",
                            marks: i < capacity ? new() { [i] = "error" } : null, i: i, x: x, predictable: true);
                        break;
                    }
                    Add("plan", LInsCheck, i == length
                            ? $"insert {x} at {i}: that is the end, so nothing needs to move."
                            : $"insert {x} at {i}: slots {i}–{length - 1} must each move one place right to open a gap.",
                        marks: Enumerable.Range(i, length - i).ToDictionary(k => k, _ => "shift"), i: i, x: x);
                    for (var k = length - 1; k >= i; k--)
                    {
                        cells[k + 1] = cells[k];
                        counters["moves"]++;
                        Add("shift", LInsShift, $"A[{k + 1}] ← A[{k}]: copy {cells[k]} to address {Address(k + 1)}.",
                            marks: new() { [k + 1] = "written", [k] = "shift" }, i: i, x: x, predictable: true);
                    }
                    cells[i] = x;
                    length++;
                    counters["accesses"]++;
                    output.Add($"inserted {x}");
                    Add("write", LInsWrite, i == length - 1
                            ? $"A[{i}] ← {x}. Length is now {length}."
                            : $"A[{i}] ← {x}. Length is now {length}; that took {length - 1 - i} move{(length - 1 - i == 1 ? "" : "s")}, which grows with n: O(n).",
                        marks: new() { [i] = "written" }, formula: Formula(i), i: i, x: x);
                    break;

                default: // removeAt
                    if (i >= length)
                    {
                        output.Add("out of bounds");
                        Add("error", LRemRead, $"removeAt {i}: index {i} is not below length {length}, so there is nothing there.",
                            marks: i < capacity ? new() { [i] = "error" } : null, i: i, predictable: true);
                        break;
                    }
                    var gone = cells[i]!.Value;
                    counters["accesses"]++;
                    Add("read", LRemRead, $"removeAt {i}: take {gone} out of slot {i}.",
                        marks: new() { [i] = "removing" }, formula: Formula(i), i: i, x: gone);
                    for (var k = i; k < length - 1; k++)
                    {
                        cells[k] = cells[k + 1];
                        counters["moves"]++;
                        Add("shift", LRemShift, $"A[{k}] ← A[{k + 1}]: move {cells[k]} one place left to close the gap.",
                            marks: new() { [k] = "written", [k + 1] = "shift" }, i: i, predictable: true);
                    }
                    cells[length - 1] = null;
                    length--;
                    output.Add(gone.ToString(CultureInfo.InvariantCulture));
                    Add("shrink", LRemShrink, $"Slot {length} is no longer used; length is now {length}. Returns {gone}.", i: i, x: gone);
                    break;
            }
        }

        currentOp = null;
        Add("done", 0,
            $"Done. {counters["accesses"]} direct access{(counters["accesses"] == 1 ? "" : "es")} (O(1) each) and {counters["moves"]} element move{(counters["moves"] == 1 ? "" : "s")} for inserts and removals (O(n)).");
        return steps;
    }
}

/// <summary>A call on the stack, top last.</summary>
public sealed record FrameView(int Id, string Call, string Note, string Status);

/// <summary>A call in the recursion tree; <paramref name="Parent"/> is null for the first call.</summary>
public sealed record CallNodeView(int Id, int? Parent, string Call, string? Result, string Status);

/// <summary>
/// Snapshot for the recursion renderer.
/// </summary>
/// <param name="Function"><c>factorial</c>, <c>fibonacci</c> or <c>hanoi</c>.</param>
/// <param name="Stack">Frames from the first call (bottom) to the running one (top).</param>
/// <param name="Calls">Every call made so far, as a tree. Status: <c>active</c>, <c>waiting</c>, <c>done</c>.</param>
/// <param name="Pegs">Towers of Hanoi only: discs on pegs A, B, C, bottom first.</param>
/// <param name="Output">The final result or the list of moves.</param>
public sealed record RecursionState(
    string Function,
    IReadOnlyList<FrameView> Stack,
    IReadOnlyList<CallNodeView> Calls,
    IReadOnlyList<IReadOnlyList<int>>? Pegs,
    IReadOnlyList<string> Output);

/// <summary>
/// Recursion and the call stack (SRS §3.2.1): factorial (a chain), Fibonacci (a tree with repeated work)
/// and the Towers of Hanoi (moves on pegs).
/// Input: <c>{ "function": "factorial", "n": 4 }</c>.
/// </summary>
public sealed class RecursionGenerator : IStepGenerator
{
    public static readonly IReadOnlyDictionary<string, (int Min, int Max)> Limits = new Dictionary<string, (int, int)>
    {
        ["factorial"] = (0, 8),
        ["fibonacci"] = (0, 6),
        ["hanoi"] = (1, 4),
    };

    public string TopicKey => "dsa.foundations.recursion";

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> CodeFor(string fn) => fn switch
    {
        "factorial" => new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] = ["factorial(n):", "  if n ≤ 1: return 1              (base case)", "  return n × factorial(n − 1)     (recursive case)"],
            ["java"] = ["long factorial(int n) {", "  if (n <= 1) return 1;", "  return n * factorial(n - 1); }"],
            ["csharp"] = ["long Factorial(int n) {", "  if (n <= 1) return 1;", "  return n * Factorial(n - 1); }"],
        },
        "fibonacci" => new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] = ["fib(n):", "  if n ≤ 1: return n               (base cases)", "  a ← fib(n − 1)", "  b ← fib(n − 2)", "  return a + b"],
            ["java"] = ["int fib(int n) {", "  if (n <= 1) return n;", "  int a = fib(n - 1);", "  int b = fib(n - 2);", "  return a + b; }"],
            ["csharp"] = ["int Fib(int n) {", "  if (n <= 1) return n;", "  var a = Fib(n - 1);", "  var b = Fib(n - 2);", "  return a + b; }"],
        },
        _ => new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "hanoi(n, from, to, via):",
                "  if n = 1: move disc 1 from → to; return     (base case)",
                "  hanoi(n − 1, from, via, to)     (park the smaller discs)",
                "  move disc n from → to",
                "  hanoi(n − 1, via, to, from)     (put them back on top)",
            ],
            ["java"] =
            [
                "void hanoi(int n, char from, char to, char via) {",
                "  if (n == 1) { move(1, from, to); return; }",
                "  hanoi(n - 1, from, via, to);",
                "  move(n, from, to);",
                "  hanoi(n - 1, via, to, from); }",
            ],
            ["csharp"] =
            [
                "void Hanoi(int n, char from, char to, char via) {",
                "  if (n == 1) { Move(1, from, to); return; }",
                "  Hanoi(n - 1, from, via, to);",
                "  Move(n, from, to);",
                "  Hanoi(n - 1, via, to, from); }",
            ],
        },
    };

    private static string? Function(JsonElement input) =>
        input.ValueKind == JsonValueKind.Object && input.TryGetProperty("function", out var f) && f.ValueKind == JsonValueKind.String &&
        Limits.ContainsKey(f.GetString()!.ToLowerInvariant())
            ? f.GetString()!.ToLowerInvariant()
            : null;

    public ValidationResult Validate(JsonElement input)
    {
        if (Function(input) is not { } fn) return ValidationResult.Fail("Choose a function: factorial, fibonacci or hanoi.");
        var (min, max) = Limits[fn];
        if (!input.TryGetProperty("n", out var n) || n.ValueKind != JsonValueKind.Number || !n.TryGetInt32(out var v))
            return ValidationResult.Fail("Enter a whole number for n.");
        return v < min || v > max
            ? ValidationResult.Fail(fn switch
            {
                "fibonacci" => $"Use n from {min} to {max} for Fibonacci: the number of calls roughly doubles each time n goes up.",
                "hanoi" => $"Use from {min} to {max} discs: each extra disc doubles the moves.",
                _ => $"Use n from {min} to {max} for factorial.",
            })
            : ValidationResult.Ok;
    }

    public StepSequence Generate(JsonElement input)
    {
        var r = Validate(input);
        if (!r.IsValid) throw new ArgumentException(r.Errors[0]);
        var fn = Function(input)!;
        return new StepSequence
        {
            TopicKey = TopicKey,
            InputHash = InputHash.Of(TopicKey, input),
            Steps = BuildSteps(fn, input.GetProperty("n").GetInt32()),
            Code = CodeFor(fn),
        };
    }

    private sealed class Frame(int id, string call)
    {
        public int Id { get; } = id;
        public string Call { get; } = call;
        public string Note { get; set; } = "";
    }

    private sealed class CallNode(int id, int? parent, string call)
    {
        public int Id { get; } = id;
        public int? Parent { get; } = parent;
        public string Call { get; } = call;
        public string? Result { get; set; }
        public bool Done { get; set; }
    }

    public static List<Step> BuildSteps(string fn, int n)
    {
        var steps = new List<Step>();
        var stack = new List<Frame>();
        var calls = new List<CallNode>();
        var output = new List<string>();
        var counters = new Dictionary<string, int> { ["calls"] = 0, ["depth"] = 0, ["maxDepth"] = 0 };
        List<int>[]? pegs = null;
        if (fn == "hanoi")
        {
            counters["moves"] = 0;
            pegs = [Enumerable.Range(1, n).Reverse().ToList(), [], []];
        }

        void Add(string action, int line, string narration, Dictionary<string, object?> variables, bool predictable = false)
        {
            counters["depth"] = stack.Count;
            var top = stack.Count > 0 ? stack[^1].Id : (int?)null;
            var onStack = stack.Select(f => f.Id).ToHashSet();
            steps.Add(new Step
            {
                Index = steps.Count,
                Action = action,
                Targets = top is { } t ? [t] : [],
                CodeLine = line,
                Variables = variables,
                State = new RecursionState(
                    fn,
                    stack.Select(f => new FrameView(f.Id, f.Call, f.Note, f.Id == top ? "active" : "waiting")).ToArray(),
                    calls.Select(c => new CallNodeView(c.Id, c.Parent, c.Call, c.Result,
                        c.Done ? "done" : c.Id == top ? "active" : onStack.Contains(c.Id) ? "waiting" : "done")).ToArray(),
                    pegs?.Select(p => (IReadOnlyList<int>)p.ToArray()).ToArray(),
                    output.ToArray()),
                Counters = new Dictionary<string, int>(counters),
                Narration = narration,
                Predictable = predictable,
            });
        }

        Frame Push(string call)
        {
            var parent = stack.Count > 0 ? stack[^1].Id : (int?)null;
            var id = calls.Count + 1;
            calls.Add(new CallNode(id, parent, call));
            var frame = new Frame(id, call);
            stack.Add(frame);
            counters["calls"]++;
            counters["maxDepth"] = Math.Max(counters["maxDepth"], stack.Count);
            return frame;
        }

        void Pop(string? result)
        {
            var frame = stack[^1];
            var node = calls[frame.Id - 1];
            node.Result = result;
            node.Done = true;
            stack.RemoveAt(stack.Count - 1);
        }

        static string S(long v) => v.ToString(CultureInfo.InvariantCulture);

        switch (fn)
        {
            case "factorial":
            {
                Add("start", 0, $"Compute factorial({n}) = {n}! by recursion. Each call waits on the call stack until the smaller call returns.",
                    new() { ["n"] = n });
                var result = Factorial(n);
                output.Add($"factorial({n}) = {S(result)}");
                Add("done", 0, $"factorial({n}) = {S(result)}. {counters["calls"]} calls, the stack was {counters["maxDepth"]} frames deep at most.",
                    new() { ["n"] = n, ["result"] = result });
                break;
            }
            case "fibonacci":
            {
                Add("start", 0, $"Compute fib({n}). Each call makes two more calls, so the calls form a tree. Watch for repeated work.",
                    new() { ["n"] = n });
                var result = Fib(n);
                var repeats = calls.GroupBy(c => c.Call).Where(g => g.Count() > 1).OrderByDescending(g => g.Count()).FirstOrDefault();
                output.Add($"fib({n}) = {result}");
                Add("done", 0, $"fib({n}) = {result} after {counters["calls"]} calls." +
                    (repeats is null ? "" : $" {repeats.Key} alone was computed {repeats.Count()} times; storing results (memoisation) would avoid that."),
                    new() { ["n"] = n, ["result"] = result });
                break;
            }
            default:
            {
                Add("start", 0, $"Move {n} disc{(n == 1 ? "" : "s")} from peg A to peg C, using B as a spare. A bigger disc may never sit on a smaller one.",
                    new() { ["n"] = n });
                Hanoi(n, 'A', 'C', 'B');
                Add("done", 0, $"All {n} discs are on C after {counters["moves"]} moves (2^{n} − 1 = {(1 << n) - 1}).",
                    new() { ["n"] = n, ["moves"] = counters["moves"] });
                break;
            }
        }

        return steps;

        long Factorial(int k)
        {
            var frame = Push($"factorial({k})");
            Dictionary<string, object?> Vars(long? result = null) => new() { ["n"] = k, ["result"] = result, ["depth"] = stack.Count };
            frame.Note = $"n = {k}";
            Add("call", 1, stack.Count == 1
                    ? $"Call factorial({k}). A new frame holding n = {k} goes on the call stack."
                    : $"Call factorial({k}). Another frame goes on top: the stack is {stack.Count} deep.",
                Vars());
            if (k <= 1)
            {
                frame.Note = $"n = {k} · base case";
                Add("base", 2, $"n = {k} ≤ 1: base case, return 1 without calling again. This is what stops the recursion.", Vars(1), true);
                Pop("1");
                Add("return", 2, stack.Count > 0 ? $"factorial({k}) returns 1 to {stack[^1].Call}." : "Returns 1.", Vars(1));
                return 1;
            }

            frame.Note = $"n = {k} · waiting for factorial({k - 1})";
            Add("recurse", 3, $"n = {k} > 1: it needs factorial({k - 1}) first, so this frame pauses.", Vars(), true);
            var sub = Factorial(k - 1);
            var result = k * sub;
            frame.Note = $"n = {k} · {k} × {S(sub)} = {S(result)}";
            Add("combine", 3, $"Back in factorial({k}): {k} × {S(sub)} = {S(result)}.", Vars(result));
            Pop(S(result));
            Add("return", 3, stack.Count > 0 ? $"factorial({k}) returns {S(result)} to {stack[^1].Call}; its frame is popped." : $"The first call returns {S(result)}; the stack is empty.",
                Vars(result));
            return result;
        }

        int Fib(int k)
        {
            var frame = Push($"fib({k})");
            Dictionary<string, object?> Vars(int? a = null, int? b = null, int? result = null) =>
                new() { ["n"] = k, ["a"] = a, ["b"] = b, ["result"] = result, ["depth"] = stack.Count };
            frame.Note = $"n = {k}";
            Add("call", 1, $"Call fib({k}). The stack is {stack.Count} deep.", Vars());
            if (k <= 1)
            {
                frame.Note = $"n = {k} · base case → {k}";
                Add("base", 2, $"n = {k} ≤ 1: base case, fib({k}) = {k}." + (stack.Count > 1 ? $" Return it to {stack[^2].Call}." : ""), Vars(result: k), true);
                Pop(S(k));
                return k;
            }

            frame.Note = $"n = {k} · computing a = fib({k - 1})";
            Add("recurse", 3, $"fib({k}) first needs a = fib({k - 1}).", Vars(), true);
            var a = Fib(k - 1);
            frame.Note = $"a = {a} · computing b = fib({k - 2})";
            Add("recurse", 4, $"Back in fib({k}) with a = {a}. Now it needs b = fib({k - 2}).", Vars(a));
            var b = Fib(k - 2);
            frame.Note = $"a = {a}, b = {b} → {a + b}";
            Pop(S(a + b));
            Add("return", 5, $"fib({k}) = a + b = {a} + {b} = {a + b}." + (stack.Count > 0 ? $" Return it to {stack[^1].Call}." : ""),
                Vars(a, b, a + b));
            return a + b;
        }

        void Hanoi(int k, char from, char to, char via)
        {
            var frame = Push($"hanoi({k}, {from}, {to}, {via})");
            Dictionary<string, object?> Vars() => new() { ["n"] = k, ["from"] = from.ToString(), ["to"] = to.ToString(), ["via"] = via.ToString(), ["depth"] = stack.Count };
            frame.Note = $"move {k} disc{(k == 1 ? "" : "s")} {from} → {to}";
            Add("call", 1, $"Call hanoi({k}, {from}, {to}, {via}): move the top {k} disc{(k == 1 ? "" : "s")} from {from} to {to}.", Vars());
            if (k == 1)
            {
                Move(1, from, to);
                Add("move", 2, $"Base case: move disc 1 from {from} to {to}.", Vars());
                Pop(null);
                return;
            }

            frame.Note = $"parking {k - 1} on {via}";
            Add("recurse", 3, $"Disc {k} can't move while {k - 1} smaller disc{(k - 1 == 1 ? " is" : "s are")} on it: first move them out of the way to {via}.", Vars(), true);
            Hanoi(k - 1, from, via, to);
            frame.Note = $"moving disc {k} {from} → {to}";
            Move(k, from, to);
            Add("move", 4, $"Back in hanoi({k}, …): disc {k} is free, so move it from {from} to {to}.", Vars());
            frame.Note = $"bringing {k - 1} back onto {to}";
            Add("recurse", 5, $"Now move the {k - 1} parked disc{(k - 1 == 1 ? "" : "s")} from {via} onto disc {k} at {to}.", Vars(), true);
            Hanoi(k - 1, via, to, from);
            Pop(null);
            Add("return", 5, $"hanoi({k}, {from}, {to}, {via}) is finished; its frame is popped.", Vars());
        }

        void Move(int disc, char from, char to)
        {
            var src = pegs![from - 'A'];
            var dst = pegs[to - 'A'];
            src.RemoveAt(src.Count - 1);
            dst.Add(disc);
            counters["moves"]++;
            output.Add($"{disc}: {from}→{to}");
        }
    }
}
