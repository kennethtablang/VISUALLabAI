using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>A node as drawn: <paramref name="Id"/> keeps it stable across steps for animation.</summary>
public sealed record ListNodeView(int Id, int Value);

/// <summary>
/// Snapshot for the linked-list renderer. Nodes are listed in link order from head.
/// </summary>
/// <param name="Nodes">The list from head to tail.</param>
/// <param name="Pointers">Variables that reference nodes (<c>cur</c>, <c>prev</c>) → position in <paramref name="Nodes"/>.</param>
/// <param name="Marks">Position → <c>active</c>, <c>new</c>, <c>found</c>, <c>visited</c>.</param>
/// <param name="Detached">A new node not linked in yet, drawn above the gap where it will go.</param>
/// <param name="DetachedAt">Gap (0 = before head) the new node will go into.</param>
/// <param name="DetachedNext">Position the new node's next points to; null = null.</param>
/// <param name="Removed">A node just unlinked, drawn below the list.</param>
/// <param name="Output">Results so far (find / remove / errors).</param>
/// <param name="CurrentOp">The operation being run.</param>
public sealed record LinkedListState(
    IReadOnlyList<ListNodeView> Nodes,
    IReadOnlyDictionary<string, int> Pointers,
    IReadOnlyDictionary<string, string> Marks,
    ListNodeView? Detached,
    int? DetachedAt,
    int? DetachedNext,
    ListNodeView? Removed,
    IReadOnlyList<string> Output,
    string? CurrentOp);

/// <summary>
/// Singly linked list (SRS §3.2.1). Ops: addFirst x, addLast x, insert x at i, remove x, find x.
/// Input: <c>{ "initial": [3, 7, 1], "ops": [ { "op": "addFirst", "value": 5 }, { "op": "find", "value": 1 } ] }</c>.
/// </summary>
public sealed class LinkedListGenerator : IStepGenerator
{
    public const int MaxInitial = 6;
    public const int MaxOps = 8;
    public const int MaxNodes = 10;

    public string TopicKey => "dsa.linear.linkedlist";

    public static readonly IReadOnlyDictionary<string, OpShape> Shapes = new Dictionary<string, OpShape>
    {
        ["addFirst"] = new(NeedsValue: true),
        ["addLast"] = new(NeedsValue: true),
        ["insert"] = new(NeedsValue: true, NeedsIndex: true),
        ["remove"] = new(NeedsValue: true),
        ["find"] = new(NeedsValue: true),
    };

    private const int LineFirstNew = 1, LineFirstLink = 2, LineLastNew = 3, LineLastWalk = 4, LineLastLink = 5,
        LineInsWalk = 6, LineInsLink = 7, LineRemHead = 8, LineRemWalk = 9, LineRemUnlink = 10,
        LineFind = 11, LineFindNext = 12, LineNotFound = 13;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "addFirst(x): node ← new Node(x)",
                "  node.next ← head; head ← node",
                "addLast(x): node ← new Node(x); if head = null: head ← node",
                "  cur ← head; while cur.next ≠ null: cur ← cur.next",
                "  cur.next ← node",
                "insert(x, i): node ← new Node(x); cur ← node at i − 1",
                "  node.next ← cur.next; cur.next ← node",
                "remove(x): if head.value = x: head ← head.next",
                "  prev ← head; while prev.next ≠ null and prev.next.value ≠ x: prev ← prev.next",
                "  if prev.next ≠ null: prev.next ← prev.next.next",
                "find(x): cur ← head; while cur ≠ null: if cur.value = x: return true",
                "  cur ← cur.next",
                "return false",
            ],
            ["java"] =
            [
                "void addFirst(int x) { Node node = new Node(x);",
                "  node.next = head; head = node; }",
                "void addLast(int x) { Node node = new Node(x); if (head == null) { head = node; return; }",
                "  Node cur = head; while (cur.next != null) cur = cur.next;",
                "  cur.next = node; }",
                "void insert(int x, int i) { Node node = new Node(x); Node cur = head; for (int k = 0; k < i - 1; k++) cur = cur.next;",
                "  node.next = cur.next; cur.next = node; }",
                "void remove(int x) { if (head.value == x) { head = head.next; return; }",
                "  Node prev = head; while (prev.next != null && prev.next.value != x) prev = prev.next;",
                "  if (prev.next != null) prev.next = prev.next.next; }",
                "boolean find(int x) { for (Node cur = head; cur != null; ) { if (cur.value == x) return true;",
                "  cur = cur.next; }",
                "  return false; }",
            ],
            ["csharp"] =
            [
                "void AddFirst(int x) { var node = new Node(x);",
                "  node.Next = head; head = node; }",
                "void AddLast(int x) { var node = new Node(x); if (head == null) { head = node; return; }",
                "  var cur = head; while (cur.Next != null) cur = cur.Next;",
                "  cur.Next = node; }",
                "void Insert(int x, int i) { var node = new Node(x); var cur = head; for (int k = 0; k < i - 1; k++) cur = cur.Next;",
                "  node.Next = cur.Next; cur.Next = node; }",
                "void Remove(int x) { if (head.Value == x) { head = head.Next; return; }",
                "  var prev = head; while (prev.Next != null && prev.Next.Value != x) prev = prev.Next;",
                "  if (prev.Next != null) prev.Next = prev.Next.Next; }",
                "bool Find(int x) { for (var cur = head; cur != null; ) { if (cur.Value == x) return true;",
                "  cur = cur.Next; }",
                "  return false; }",
            ],
        };

    public ValidationResult Validate(JsonElement input)
    {
        var r = OpsInput.Validate(input, Shapes, MaxOps, out var ops);
        if (!r.IsValid) return r;

        if (!input.TryGetProperty("initial", out var initial) || initial.ValueKind != JsonValueKind.Array)
            return ValidationResult.Fail("Start with a list of numbers (it may be empty).");
        if (initial.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out _)))
            return ValidationResult.Fail("Starting values must be whole numbers.");
        var start = initial.EnumerateArray().Select(e => e.GetInt32()).ToArray();
        if (start.Length > MaxInitial)
            return ValidationResult.Fail($"Start with at most {MaxInitial} values.");
        if (start.Any(v => v is < ArrayInput.MinValue or > ArrayInput.MaxValue))
            return ValidationResult.Fail($"Values must be from {ArrayInput.MinValue} to {ArrayInput.MaxValue}.");

        var adds = ops.Count(o => o.Name is "addFirst" or "addLast" or "insert");
        return start.Length + adds > MaxNodes
            ? ValidationResult.Fail($"Keep the list to {MaxNodes} nodes or fewer so it fits on screen.")
            : ValidationResult.Ok;
    }

    public StepSequence Generate(JsonElement input) => new()
    {
        TopicKey = TopicKey,
        InputHash = InputHash.Of(TopicKey, input),
        Steps = BuildSteps(input.GetProperty("initial").EnumerateArray().Select(e => e.GetInt32()).ToArray(),
            OpsInput.Read(input, Shapes, MaxOps)),
        Code = Code,
    };

    public static List<Step> BuildSteps(int[] initial, IReadOnlyList<Op> ops)
    {
        var nodes = new List<ListNodeView>();
        var nextId = 1;
        foreach (var v in initial) nodes.Add(new ListNodeView(nextId++, v));

        var steps = new List<Step>();
        var output = new List<string>();
        var counters = new Dictionary<string, int> { ["length"] = nodes.Count, ["hops"] = 0 };
        string? currentOp = null;

        void Add(string action, int line, string narration, Dictionary<string, int>? pointers = null,
            Dictionary<int, string>? marks = null, ListNodeView? detached = null, int? detachedAt = null,
            int? detachedNext = null, ListNodeView? removed = null, int[]? targets = null, int? x = null,
            bool predictable = false)
        {
            counters["length"] = nodes.Count;
            var ptrs = pointers ?? new Dictionary<string, int>();
            steps.Add(new Step
            {
                Index = steps.Count,
                Action = action,
                Targets = targets ?? [],
                CodeLine = line,
                Variables = new Dictionary<string, object?>
                {
                    ["head"] = nodes.Count > 0 ? nodes[0].Value : null,
                    ["cur"] = ptrs.TryGetValue("cur", out var c) && c < nodes.Count ? nodes[c].Value : null,
                    ["prev"] = ptrs.TryGetValue("prev", out var p) && p < nodes.Count ? nodes[p].Value : null,
                    ["x"] = x,
                    ["length"] = nodes.Count,
                },
                State = new LinkedListState(nodes.ToArray(), ptrs,
                    (marks ?? []).ToDictionary(kv => kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), kv => kv.Value),
                    detached, detachedAt, detachedNext, removed, output.ToArray(), currentOp),
                Counters = new Dictionary<string, int>(counters),
                Narration = narration,
                Predictable = predictable,
            });
        }

        static Dictionary<int, string> Visited(int upTo) =>
            Enumerable.Range(0, Math.Max(upTo, 0)).ToDictionary(i => i, _ => "visited");

        Add("start", 0, nodes.Count == 0
            ? "An empty list: head is null."
            : $"A list of {nodes.Count} node{(nodes.Count == 1 ? "" : "s")}. Each node holds a value and a link to the next node; the last links to null.");

        foreach (var op in ops)
        {
            currentOp = op.ToString();
            var x = op.Value!.Value;
            switch (op.Name)
            {
                case "addFirst":
                    InsertAt(0, LineFirstNew, LineFirstLink, walkLine: LineFirstNew, x);
                    break;

                case "addLast":
                    InsertAt(nodes.Count, LineLastNew, LineLastLink, walkLine: LineLastWalk, x);
                    break;

                case "insert":
                    var i = op.Index!.Value;
                    if (i > nodes.Count)
                    {
                        output.Add("error");
                        Add("error", LineInsWalk,
                            $"insert {x} at {i}: the list has only {nodes.Count} node{(nodes.Count == 1 ? "" : "s")}, so position {i} doesn’t exist. Nothing changes.",
                            x: x, predictable: true);
                        break;
                    }
                    InsertAt(i, LineInsWalk, LineInsLink, walkLine: LineInsWalk, x);
                    break;

                case "remove":
                    Remove(x);
                    break;

                default:
                    Find(x);
                    break;
            }
        }

        currentOp = null;
        Add("done", 0, nodes.Count == 0
            ? "Done. The list is empty."
            : $"Done. The list is {string.Join(" → ", nodes.Select(n => n.Value))} → null.");
        return steps;

        void InsertAt(int at, int newLine, int linkLine, int walkLine, int x)
        {
            var node = new ListNodeView(nextId++, x);
            Add("create", newLine, $"Create a new node holding {x}. Its next is null for now.",
                detached: node, detachedAt: at, x: x);

            if (nodes.Count == 0)
            {
                nodes.Add(node);
                Add("link", linkLine, $"The list was empty, so head now points to the new node {x}.",
                    marks: new() { [0] = "new" }, targets: [0], x: x);
                return;
            }

            if (at == 0)
            {
                Add("linkNext", LineFirstLink, $"node.next ← head: the new node now points to {nodes[0].Value}.",
                    detached: node, detachedAt: 0, detachedNext: 0, x: x);
                nodes.Insert(0, node);
                Add("link", LineFirstLink, $"head ← node: {x} is the new first node.",
                    marks: new() { [0] = "new" }, targets: [0], x: x);
                return;
            }

            // Walk to the node before the gap.
            var cur = 0;
            Add("walk", walkLine, $"Start at head ({nodes[0].Value}) to find the node before position {at}.",
                pointers: new() { ["cur"] = cur }, marks: new() { [cur] = "active" }, detached: node, detachedAt: at, x: x);
            while (cur < at - 1)
            {
                cur++;
                counters["hops"]++;
                Add("walk", walkLine, $"cur ← cur.next: move to {nodes[cur].Value}.",
                    pointers: new() { ["cur"] = cur }, marks: new() { [cur] = "active" }, detached: node, detachedAt: at, x: x,
                    predictable: true);
            }

            var after = at < nodes.Count ? at : (int?)null;
            Add("linkNext", linkLine,
                after is { } a ? $"node.next ← cur.next: the new node points to {nodes[a].Value}." : "cur is the last node, so the new node's next stays null.",
                pointers: new() { ["cur"] = cur }, marks: new() { [cur] = "active" }, detached: node, detachedAt: at,
                detachedNext: after, x: x);
            nodes.Insert(at, node);
            Add("link", linkLine, $"cur.next ← node: {nodes[cur].Value} now links to {x}. The list grew to {nodes.Count} nodes.",
                pointers: new() { ["cur"] = cur }, marks: new() { [at] = "new" }, targets: [at], x: x);
        }

        void Remove(int x)
        {
            if (nodes.Count == 0)
            {
                output.Add("not found");
                Add("notFound", LineRemHead, $"remove {x}: the list is empty, so there is nothing to remove.", x: x);
                return;
            }

            Add("compare", LineRemHead, $"remove {x}: is the head's value ({nodes[0].Value}) equal to {x}?",
                marks: new() { [0] = "active" }, targets: [0], x: x, predictable: true);
            if (nodes[0].Value == x)
            {
                var gone = nodes[0];
                nodes.RemoveAt(0);
                output.Add($"removed {x}");
                Add("unlink", LineRemHead,
                    nodes.Count > 0 ? $"Yes. head ← head.next: the list now starts at {nodes[0].Value}." : "Yes. head ← head.next, which is null: the list is empty.",
                    removed: gone, x: x);
                return;
            }

            var prev = 0;
            while (true)
            {
                if (prev + 1 >= nodes.Count)
                {
                    output.Add("not found");
                    Add("notFound", LineRemUnlink, $"prev.next is null: {x} is not in the list. Nothing is removed.",
                        pointers: new() { ["prev"] = prev }, marks: Visited(nodes.Count), x: x);
                    return;
                }

                var marks = Visited(prev + 1);
                marks[prev + 1] = "active";
                Add("compare", LineRemWalk, $"Is prev.next's value ({nodes[prev + 1].Value}) equal to {x}?",
                    pointers: new() { ["prev"] = prev }, marks: marks, targets: [prev + 1], x: x, predictable: true);
                if (nodes[prev + 1].Value == x)
                {
                    var gone = nodes[prev + 1];
                    nodes.RemoveAt(prev + 1);
                    output.Add($"removed {x}");
                    Add("unlink", LineRemUnlink,
                        prev + 1 < nodes.Count
                            ? $"prev.next ← prev.next.next: {nodes[prev].Value} now skips {x} and links to {nodes[prev + 1].Value}."
                            : $"prev.next ← null: {nodes[prev].Value} is the new last node.",
                        pointers: new() { ["prev"] = prev }, removed: gone, x: x);
                    return;
                }

                prev++;
                counters["hops"]++;
                Add("walk", LineRemWalk, $"No. prev ← prev.next: move to {nodes[prev].Value}.",
                    pointers: new() { ["prev"] = prev }, marks: Visited(prev), x: x);
            }
        }

        void Find(int x)
        {
            for (var cur = 0; cur < nodes.Count; cur++)
            {
                if (cur > 0) counters["hops"]++;
                var marks = Visited(cur);
                marks[cur] = "active";
                Add("compare", LineFind, $"find {x}: is cur's value ({nodes[cur].Value}) equal to {x}?",
                    pointers: new() { ["cur"] = cur }, marks: marks, targets: [cur], x: x, predictable: true);
                if (nodes[cur].Value == x)
                {
                    marks[cur] = "found";
                    output.Add($"found at {cur}");
                    Add("found", LineFind, $"Yes: {x} is at position {cur} (counting from 0 at head).",
                        pointers: new() { ["cur"] = cur }, marks: marks, targets: [cur], x: x);
                    return;
                }

                if (cur + 1 < nodes.Count)
                    Add("walk", LineFindNext, $"No. cur ← cur.next: move to {nodes[cur + 1].Value}.",
                        pointers: new() { ["cur"] = cur + 1 }, marks: Visited(cur + 1), x: x);
            }

            output.Add("not found");
            Add("notFound", LineNotFound, $"cur reached null: {x} is not in the list.", marks: Visited(nodes.Count), x: x);
        }
    }
}
