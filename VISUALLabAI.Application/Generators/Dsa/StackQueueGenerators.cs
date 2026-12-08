using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>Collects steps for the cell topics so each generator only describes its operations.</summary>
internal sealed class CellStepBuilder(string layout, int capacity)
{
    public List<Step> Steps { get; } = [];
    public int?[] Cells { get; } = new int?[capacity];
    public List<string> Output { get; } = [];
    public Dictionary<string, int> Counters { get; } = new();
    public string? CurrentOp { get; set; }

    public void Add(string action, int line, string narration, Dictionary<string, int> pointers,
        Dictionary<string, object?> variables, int[]? targets = null, Dictionary<int, string>? marks = null,
        int? incoming = null, int? outgoing = null, bool predictable = false)
    {
        Steps.Add(new Step
        {
            Index = Steps.Count,
            Action = action,
            Targets = targets ?? [],
            CodeLine = line,
            Variables = variables,
            State = new CellsState(layout, (int?[])Cells.Clone(), pointers,
                (marks ?? []).ToDictionary(kv => kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), kv => kv.Value),
                incoming, outgoing, Output.ToArray(), CurrentOp),
            Counters = new Dictionary<string, int>(Counters),
            Narration = narration,
            Predictable = predictable,
        });
    }
}

/// <summary>
/// Stack on an array (SRS §3.2.1, LIFO). Ops: push x, pop, peek; overflow and underflow are shown, not hidden.
/// Input: <c>{ "capacity": 5, "ops": [ { "op": "push", "value": 4 }, { "op": "pop" } ] }</c>.
/// </summary>
public sealed class StackGenerator : IStepGenerator
{
    public const int MinCapacity = 2, MaxCapacity = 8;

    public string TopicKey => "dsa.linear.stack";

    public static readonly IReadOnlyDictionary<string, OpShape> Shapes = new Dictionary<string, OpShape>
    {
        ["push"] = new(NeedsValue: true),
        ["pop"] = new(),
        ["peek"] = new(),
    };

    private const int LinePushCheck = 1, LinePush = 2, LinePopCheck = 3, LinePop = 4, LinePeekCheck = 5, LinePeek = 6;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "push(x): if top = capacity − 1: overflow",
                "  top ← top + 1; A[top] ← x",
                "pop(): if top = −1: underflow",
                "  x ← A[top]; top ← top − 1; return x",
                "peek(): if top = −1: underflow",
                "  return A[top]",
            ],
            ["java"] =
            [
                "void push(int x) { if (top == a.length - 1) throw new IllegalStateException(\"overflow\");",
                "  a[++top] = x; }",
                "int pop() { if (top == -1) throw new IllegalStateException(\"underflow\");",
                "  return a[top--]; }",
                "int peek() { if (top == -1) throw new IllegalStateException(\"underflow\");",
                "  return a[top]; }",
            ],
            ["csharp"] =
            [
                "void Push(int x) { if (top == a.Length - 1) throw new InvalidOperationException(\"overflow\");",
                "  a[++top] = x; }",
                "int Pop() { if (top == -1) throw new InvalidOperationException(\"underflow\");",
                "  return a[top--]; }",
                "int Peek() { if (top == -1) throw new InvalidOperationException(\"underflow\");",
                "  return a[top]; }",
            ],
        };

    public ValidationResult Validate(JsonElement input)
    {
        var r = OpsInput.Validate(input, Shapes, OpsInput.MaxOps, out _);
        if (!r.IsValid) return r;
        return OpsInput.Int(input, "capacity", MinCapacity, MaxCapacity) is null
            ? ValidationResult.Fail($"Capacity must be from {MinCapacity} to {MaxCapacity}.")
            : ValidationResult.Ok;
    }

    public StepSequence Generate(JsonElement input) => new()
    {
        TopicKey = TopicKey,
        InputHash = InputHash.Of(TopicKey, input),
        Steps = BuildSteps(OpsInput.Int(input, "capacity", MinCapacity, MaxCapacity)!.Value,
            OpsInput.Read(input, Shapes, OpsInput.MaxOps)),
        Code = Code,
    };

    public static List<Step> BuildSteps(int capacity, IReadOnlyList<Op> ops)
    {
        var b = new CellStepBuilder("stack", capacity);
        var top = -1;
        b.Counters["size"] = 0;
        b.Counters["pushes"] = 0;
        b.Counters["pops"] = 0;

        Dictionary<string, int> Ptrs() => top >= 0 ? new() { ["top"] = top } : new();
        Dictionary<string, object?> Vars(int? x = null) => new() { ["top"] = top, ["capacity"] = capacity, ["x"] = x };

        b.Add("start", 0, $"An empty stack of capacity {capacity}. top = −1 means nothing is stored yet.", Ptrs(), Vars());

        foreach (var op in ops)
        {
            b.CurrentOp = op.ToString();
            switch (op.Name)
            {
                case "push":
                    var x = op.Value!.Value;
                    if (top == capacity - 1)
                    {
                        b.Output.Add("overflow");
                        b.Add("overflow", LinePushCheck,
                            $"push {x}: the stack is full (top = {top} = capacity − 1). Overflow: {x} is not added.",
                            Ptrs(), Vars(x), targets: [top], marks: new() { [top] = "error" }, incoming: x, predictable: true);
                        break;
                    }
                    b.Add("incoming", LinePushCheck,
                        $"push {x}: top = {top}, so there is room (capacity {capacity}).",
                        Ptrs(), Vars(x), incoming: x, predictable: true);
                    top++;
                    b.Cells[top] = x;
                    b.Counters["size"]++;
                    b.Counters["pushes"]++;
                    b.Add("push", LinePush, $"top moves up to {top} and A[{top}] ← {x}. {x} is now on top.",
                        Ptrs(), Vars(x), targets: [top], marks: new() { [top] = "new" });
                    break;

                case "pop":
                    if (top == -1)
                    {
                        b.Output.Add("underflow");
                        b.Add("underflow", LinePopCheck, "pop: the stack is empty (top = −1). Underflow: nothing to remove.",
                            Ptrs(), Vars(), predictable: true);
                        break;
                    }
                    var v = b.Cells[top]!.Value;
                    b.Add("read", LinePop, $"pop: read the top value, A[{top}] = {v}.",
                        Ptrs(), Vars(v), targets: [top], marks: new() { [top] = "active" }, predictable: true);
                    b.Cells[top] = null;
                    top--;
                    b.Counters["size"]--;
                    b.Counters["pops"]++;
                    b.Output.Add(v.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    b.Add("pop", LinePop,
                        top >= 0 ? $"top moves down to {top}. pop returns {v}." : $"top moves down to −1 (empty). pop returns {v}.",
                        Ptrs(), Vars(v), targets: [top + 1], outgoing: v);
                    break;

                default: // peek
                    if (top == -1)
                    {
                        b.Output.Add("underflow");
                        b.Add("underflow", LinePeekCheck, "peek: the stack is empty (top = −1). Underflow: there is no top value.",
                            Ptrs(), Vars(), predictable: true);
                        break;
                    }
                    var p = b.Cells[top]!.Value;
                    b.Output.Add(p.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    b.Add("peek", LinePeek, $"peek returns the top value, {p}, without removing it.",
                        Ptrs(), Vars(p), targets: [top], marks: new() { [top] = "active" }, predictable: true);
                    break;
            }
        }

        b.CurrentOp = null;
        b.Add("done", 0,
            $"Done. {b.Counters["size"]} value{(b.Counters["size"] == 1 ? "" : "s")} left on the stack. Last in, first out.",
            Ptrs(), Vars());
        return b.Steps;
    }
}

/// <summary>
/// Circular queue on an array (SRS §3.2.1, FIFO). Ops: enqueue x, dequeue, peek.
/// rear is the next free slot; both indices wrap with mod capacity.
/// Input: <c>{ "capacity": 5, "ops": [ { "op": "enqueue", "value": 4 }, { "op": "dequeue" } ] }</c>.
/// </summary>
public sealed class QueueGenerator : IStepGenerator
{
    public const int MinCapacity = 2, MaxCapacity = 8;

    public string TopicKey => "dsa.linear.queue";

    public static readonly IReadOnlyDictionary<string, OpShape> Shapes = new Dictionary<string, OpShape>
    {
        ["enqueue"] = new(NeedsValue: true),
        ["dequeue"] = new(),
        ["peek"] = new(),
    };

    private const int LineEnqCheck = 1, LineEnq = 2, LineDeqCheck = 3, LineDeq = 4, LinePeekCheck = 5, LinePeek = 6;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "enqueue(x): if size = capacity: overflow",
                "  A[rear] ← x; rear ← (rear + 1) mod capacity; size ← size + 1",
                "dequeue(): if size = 0: underflow",
                "  x ← A[front]; front ← (front + 1) mod capacity; size ← size − 1; return x",
                "peek(): if size = 0: underflow",
                "  return A[front]",
            ],
            ["java"] =
            [
                "void enqueue(int x) { if (size == a.length) throw new IllegalStateException(\"overflow\");",
                "  a[rear] = x; rear = (rear + 1) % a.length; size++; }",
                "int dequeue() { if (size == 0) throw new IllegalStateException(\"underflow\");",
                "  int x = a[front]; front = (front + 1) % a.length; size--; return x; }",
                "int peek() { if (size == 0) throw new IllegalStateException(\"underflow\");",
                "  return a[front]; }",
            ],
            ["csharp"] =
            [
                "void Enqueue(int x) { if (size == a.Length) throw new InvalidOperationException(\"overflow\");",
                "  a[rear] = x; rear = (rear + 1) % a.Length; size++; }",
                "int Dequeue() { if (size == 0) throw new InvalidOperationException(\"underflow\");",
                "  int x = a[front]; front = (front + 1) % a.Length; size--; return x; }",
                "int Peek() { if (size == 0) throw new InvalidOperationException(\"underflow\");",
                "  return a[front]; }",
            ],
        };

    public ValidationResult Validate(JsonElement input)
    {
        var r = OpsInput.Validate(input, Shapes, OpsInput.MaxOps, out _);
        if (!r.IsValid) return r;
        return OpsInput.Int(input, "capacity", MinCapacity, MaxCapacity) is null
            ? ValidationResult.Fail($"Capacity must be from {MinCapacity} to {MaxCapacity}.")
            : ValidationResult.Ok;
    }

    public StepSequence Generate(JsonElement input) => new()
    {
        TopicKey = TopicKey,
        InputHash = InputHash.Of(TopicKey, input),
        Steps = BuildSteps(OpsInput.Int(input, "capacity", MinCapacity, MaxCapacity)!.Value,
            OpsInput.Read(input, Shapes, OpsInput.MaxOps)),
        Code = Code,
    };

    public static List<Step> BuildSteps(int capacity, IReadOnlyList<Op> ops)
    {
        var b = new CellStepBuilder("queue", capacity);
        int front = 0, rear = 0, size = 0;
        b.Counters["size"] = 0;
        b.Counters["enqueued"] = 0;
        b.Counters["dequeued"] = 0;

        Dictionary<string, int> Ptrs() => new() { ["front"] = front, ["rear"] = rear };
        Dictionary<string, object?> Vars(int? x = null) =>
            new() { ["front"] = front, ["rear"] = rear, ["size"] = size, ["capacity"] = capacity, ["x"] = x };

        b.Add("start", 0,
            $"An empty circular queue of capacity {capacity}. front is where values leave, rear is the next free slot.",
            Ptrs(), Vars());

        foreach (var op in ops)
        {
            b.CurrentOp = op.ToString();
            switch (op.Name)
            {
                case "enqueue":
                    var x = op.Value!.Value;
                    if (size == capacity)
                    {
                        b.Output.Add("overflow");
                        b.Add("overflow", LineEnqCheck,
                            $"enqueue {x}: all {capacity} slots are used. Overflow: {x} is not added.",
                            Ptrs(), Vars(x), targets: [rear], marks: new() { [rear] = "error" }, incoming: x, predictable: true);
                        break;
                    }
                    b.Add("incoming", LineEnqCheck, $"enqueue {x}: size {size} < {capacity}, so it goes into slot rear = {rear}.",
                        Ptrs(), Vars(x), targets: [rear], marks: new() { [rear] = "active" }, incoming: x, predictable: true);
                    var at = rear;
                    b.Cells[rear] = x;
                    rear = (rear + 1) % capacity;
                    size++;
                    b.Counters["size"] = size;
                    b.Counters["enqueued"]++;
                    b.Add("enqueue", LineEnq,
                        $"A[{at}] ← {x}. rear moves to {rear}" + (rear == 0 && at == capacity - 1 ? " (it wraps around to the start)." : "."),
                        Ptrs(), Vars(x), targets: [at], marks: new() { [at] = "new" });
                    break;

                case "dequeue":
                    if (size == 0)
                    {
                        b.Output.Add("underflow");
                        b.Add("underflow", LineDeqCheck, "dequeue: the queue is empty. Underflow: nothing to remove.",
                            Ptrs(), Vars(), predictable: true);
                        break;
                    }
                    var v = b.Cells[front]!.Value;
                    b.Add("read", LineDeq, $"dequeue: the oldest value is at front = {front}: {v}.",
                        Ptrs(), Vars(v), targets: [front], marks: new() { [front] = "active" }, predictable: true);
                    var from = front;
                    b.Cells[front] = null;
                    front = (front + 1) % capacity;
                    size--;
                    b.Counters["size"] = size;
                    b.Counters["dequeued"]++;
                    b.Output.Add(v.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    b.Add("dequeue", LineDeq,
                        $"front moves to {front}" + (front == 0 && from == capacity - 1 ? " (wrapping around)" : "") + $". dequeue returns {v}.",
                        Ptrs(), Vars(v), targets: [from], outgoing: v);
                    break;

                default: // peek
                    if (size == 0)
                    {
                        b.Output.Add("underflow");
                        b.Add("underflow", LinePeekCheck, "peek: the queue is empty. Underflow: there is no front value.",
                            Ptrs(), Vars(), predictable: true);
                        break;
                    }
                    var p = b.Cells[front]!.Value;
                    b.Output.Add(p.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    b.Add("peek", LinePeek, $"peek returns the front value, {p}, without removing it.",
                        Ptrs(), Vars(p), targets: [front], marks: new() { [front] = "active" }, predictable: true);
                    break;
            }
        }

        b.CurrentOp = null;
        b.Add("done", 0, $"Done. {size} value{(size == 1 ? "" : "s")} waiting in the queue. First in, first out.", Ptrs(), Vars());
        return b.Steps;
    }
}
