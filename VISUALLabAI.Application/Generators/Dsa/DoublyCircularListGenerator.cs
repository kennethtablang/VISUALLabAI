using System.Globalization;
using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>
/// Snapshot for the doubly / circular list renderer. Nodes are listed from head to tail.
/// </summary>
/// <param name="Kind"><c>doubly</c> (prev and next links, null at both ends) or <c>circular</c> (tail.next is head).</param>
/// <param name="Nodes">The list from head to tail.</param>
/// <param name="Pointers"><c>head</c>, <c>tail</c>, <c>cur</c> → position.</param>
/// <param name="Marks">Position → <c>active</c>, <c>new</c>, <c>found</c>, <c>visited</c>, <c>removing</c>.</param>
/// <param name="Detached">A new node not linked in yet.</param>
/// <param name="DetachedAt">Gap (0 = before head, Nodes.Count = after tail) it will go into.</param>
/// <param name="DetachedNote">Its links so far, e.g. <c>prev → 7 · next → null</c>.</param>
/// <param name="Removed">A node just unlinked.</param>
/// <param name="Output">Results so far.</param>
/// <param name="CurrentOp">The operation being run.</param>
public sealed record ListVariantState(
    string Kind,
    IReadOnlyList<ListNodeView> Nodes,
    IReadOnlyDictionary<string, int> Pointers,
    IReadOnlyDictionary<string, string> Marks,
    ListNodeView? Detached,
    int? DetachedAt,
    string? DetachedNote,
    ListNodeView? Removed,
    IReadOnlyList<string> Output,
    string? CurrentOp);

/// <summary>
/// Doubly linked list and circular (singly) linked list (SRS §3.2.1).
/// Input: <c>{ "kind": "doubly", "initial": [3, 7, 1], "ops": [ { "op": "addLast", "value": 9 }, { "op": "removeLast" } ] }</c>.
/// Doubly: addFirst, addLast, removeFirst, removeLast, remove x, find x, backward.
/// Circular: addFirst, addLast, removeFirst, removeLast, remove x, find x, traverse.
/// </summary>
public sealed class DoublyCircularListGenerator : IStepGenerator
{
    public const int MaxInitial = 6;
    public const int MaxOps = 8;
    public const int MaxNodes = 10;

    public string TopicKey => "dsa.linear.doublylinkedlist";

    private static Dictionary<string, OpShape> Common() => new()
    {
        ["addFirst"] = new(NeedsValue: true),
        ["addLast"] = new(NeedsValue: true),
        ["removeFirst"] = new(),
        ["removeLast"] = new(),
        ["remove"] = new(NeedsValue: true),
        ["find"] = new(NeedsValue: true),
    };

    public static readonly IReadOnlyDictionary<string, OpShape> DoublyShapes =
        new Dictionary<string, OpShape>(Common()) { ["backward"] = new() };

    public static readonly IReadOnlyDictionary<string, OpShape> CircularShapes =
        new Dictionary<string, OpShape>(Common()) { ["traverse"] = new() };

    // Code lines (same numbering idea per kind; see the listings).
    private const int DAddFirst = 1, DAddFirstLink = 2, DAddLast = 3, DAddLastLink = 4, DRemFirst = 5, DRemFirstFix = 6,
        DRemLast = 7, DRemLastFix = 8, DRemWalk = 9, DRemUnlink = 10, DFind = 11, DBack = 12;

    private const int CAddFirst = 1, CAddFirstLink = 2, CAddLast = 3, CRemFirst = 4, CRemFirstFix = 5,
        CRemLastWalk = 6, CRemLastFix = 7, CRemove = 8, CFind = 9, CNotFound = 10, CTraverse = 11;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> DoublyCode =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "addFirst(x): node ← new Node(x); node.next ← head",
                "  if head ≠ null: head.prev ← node else: tail ← node;  head ← node",
                "addLast(x): node ← new Node(x); node.prev ← tail",
                "  if tail ≠ null: tail.next ← node else: head ← node;  tail ← node",
                "removeFirst(): head ← head.next",
                "  if head ≠ null: head.prev ← null else: tail ← null",
                "removeLast(): tail ← tail.prev   (no walk: O(1))",
                "  if tail ≠ null: tail.next ← null else: head ← null",
                "remove(x): cur ← head; while cur.value ≠ x: cur ← cur.next",
                "  cur.prev.next ← cur.next; cur.next.prev ← cur.prev",
                "find(x): cur ← head; while cur ≠ null: if cur.value = x: return true; cur ← cur.next",
                "backward(): cur ← tail; while cur ≠ null: visit(cur); cur ← cur.prev",
            ],
            ["java"] =
            [
                "void addFirst(int x) { Node n = new Node(x); n.next = head;",
                "  if (head != null) head.prev = n; else tail = n; head = n; }",
                "void addLast(int x) { Node n = new Node(x); n.prev = tail;",
                "  if (tail != null) tail.next = n; else head = n; tail = n; }",
                "int removeFirst() { int v = head.value; head = head.next;",
                "  if (head != null) head.prev = null; else tail = null; return v; }",
                "int removeLast() { int v = tail.value; tail = tail.prev;",
                "  if (tail != null) tail.next = null; else head = null; return v; }",
                "void remove(int x) { Node cur = head; while (cur != null && cur.value != x) cur = cur.next;",
                "  if (cur.prev != null) cur.prev.next = cur.next; if (cur.next != null) cur.next.prev = cur.prev; }",
                "boolean find(int x) { for (Node c = head; c != null; c = c.next) if (c.value == x) return true; return false; }",
                "void backward() { for (Node c = tail; c != null; c = c.prev) visit(c); }",
            ],
            ["csharp"] =
            [
                "void AddFirst(int x) { var n = new Node(x) { Next = head };",
                "  if (head != null) head.Prev = n; else tail = n; head = n; }",
                "void AddLast(int x) { var n = new Node(x) { Prev = tail };",
                "  if (tail != null) tail.Next = n; else head = n; tail = n; }",
                "int RemoveFirst() { var v = head.Value; head = head.Next;",
                "  if (head != null) head.Prev = null; else tail = null; return v; }",
                "int RemoveLast() { var v = tail.Value; tail = tail.Prev;",
                "  if (tail != null) tail.Next = null; else head = null; return v; }",
                "void Remove(int x) { var cur = head; while (cur != null && cur.Value != x) cur = cur.Next;",
                "  if (cur.Prev != null) cur.Prev.Next = cur.Next; if (cur.Next != null) cur.Next.Prev = cur.Prev; }",
                "bool Find(int x) { for (var c = head; c != null; c = c.Next) if (c.Value == x) return true; return false; }",
                "void Backward() { for (var c = tail; c != null; c = c.Prev) Visit(c); }",
            ],
        };

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> CircularCode =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "addFirst(x): node ← new Node(x); if tail = null: node.next ← node; tail ← node",
                "  else: node.next ← tail.next; tail.next ← node   (node is the new head)",
                "addLast(x): addFirst(x); tail ← node   (same links, then tail moves)",
                "removeFirst(): head ← tail.next",
                "  if head = tail: tail ← null else: tail.next ← head.next",
                "removeLast(): cur ← tail.next; while cur.next ≠ tail: cur ← cur.next   (walk: O(n))",
                "  cur.next ← tail.next; tail ← cur",
                "remove(x): prev ← tail; repeat: if prev.next.value = x: unlink it; prev ← prev.next; until back at tail",
                "find(x): cur ← tail.next; do: if cur.value = x: return true; cur ← cur.next; while cur ≠ tail.next",
                "  return false",
                "traverse(): cur ← head; do: visit(cur); cur ← cur.next; while cur ≠ head",
            ],
            ["java"] =
            [
                "void addFirst(int x) { Node n = new Node(x); if (tail == null) { n.next = n; tail = n; }",
                "  else { n.next = tail.next; tail.next = n; } }",
                "void addLast(int x) { addFirst(x); tail = tail.next; }",
                "int removeFirst() { Node head = tail.next;",
                "  if (head == tail) tail = null; else tail.next = head.next; return head.value; }",
                "int removeLast() { Node cur = tail.next; while (cur.next != tail) cur = cur.next;",
                "  int v = tail.value; cur.next = tail.next; tail = cur; return v; }",
                "void remove(int x) { Node p = tail; do { if (p.next.value == x) { /* unlink, fix tail */ return; } p = p.next; } while (p != tail); }",
                "boolean find(int x) { Node c = tail.next; do { if (c.value == x) return true; c = c.next; } while (c != tail.next);",
                "  return false; }",
                "void traverse() { Node c = tail.next; do { visit(c); c = c.next; } while (c != tail.next); }",
            ],
            ["csharp"] =
            [
                "void AddFirst(int x) { var n = new Node(x); if (tail == null) { n.Next = n; tail = n; }",
                "  else { n.Next = tail.Next; tail.Next = n; } }",
                "void AddLast(int x) { AddFirst(x); tail = tail.Next; }",
                "int RemoveFirst() { var head = tail.Next;",
                "  if (head == tail) tail = null; else tail.Next = head.Next; return head.Value; }",
                "int RemoveLast() { var cur = tail.Next; while (cur.Next != tail) cur = cur.Next;",
                "  var v = tail.Value; cur.Next = tail.Next; tail = cur; return v; }",
                "void Remove(int x) { var p = tail; do { if (p.Next.Value == x) { /* unlink, fix tail */ return; } p = p.Next; } while (p != tail); }",
                "bool Find(int x) { var c = tail.Next; do { if (c.Value == x) return true; c = c.Next; } while (c != tail.Next);",
                "  return false; }",
                "void Traverse() { var c = tail.Next; do { Visit(c); c = c.Next; } while (c != tail.Next); }",
            ],
        };

    private static string? Kind(JsonElement input) =>
        input.ValueKind == JsonValueKind.Object && input.TryGetProperty("kind", out var k) && k.ValueKind == JsonValueKind.String &&
        k.GetString()!.ToLowerInvariant() is "doubly" or "circular"
            ? k.GetString()!.ToLowerInvariant()
            : null;

    public ValidationResult Validate(JsonElement input)
    {
        var kind = Kind(input);
        if (kind is null) return ValidationResult.Fail("Choose a kind: doubly or circular.");
        var r = OpsInput.Validate(input, kind == "doubly" ? DoublyShapes : CircularShapes, MaxOps, out var ops);
        if (!r.IsValid) return r;

        if (!input.TryGetProperty("initial", out var initial) || initial.ValueKind != JsonValueKind.Array)
            return ValidationResult.Fail("Start with a list of numbers (it may be empty).");
        if (initial.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out _)))
            return ValidationResult.Fail("Starting values must be whole numbers.");
        var start = initial.EnumerateArray().Select(e => e.GetInt32()).ToArray();
        if (start.Length > MaxInitial) return ValidationResult.Fail($"Start with at most {MaxInitial} values.");
        if (start.Any(v => v is < ArrayInput.MinValue or > ArrayInput.MaxValue))
            return ValidationResult.Fail($"Values must be from {ArrayInput.MinValue} to {ArrayInput.MaxValue}.");
        var adds = ops.Count(o => o.Name is "addFirst" or "addLast");
        return start.Length + adds > MaxNodes
            ? ValidationResult.Fail($"Keep the list to {MaxNodes} nodes or fewer so it fits on screen.")
            : ValidationResult.Ok;
    }

    public StepSequence Generate(JsonElement input)
    {
        var r = Validate(input);
        if (!r.IsValid) throw new ArgumentException(r.Errors[0]);
        var kind = Kind(input)!;
        var initial = input.GetProperty("initial").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        var ops = OpsInput.Read(input, kind == "doubly" ? DoublyShapes : CircularShapes, MaxOps);
        return new StepSequence
        {
            TopicKey = TopicKey,
            InputHash = InputHash.Of(TopicKey, input),
            Steps = BuildSteps(kind, initial, ops),
            Code = kind == "doubly" ? DoublyCode : CircularCode,
        };
    }

    public static List<Step> BuildSteps(string kind, int[] initial, IReadOnlyList<Op> ops)
    {
        var doubly = kind == "doubly";
        var nodes = new List<ListNodeView>();
        var nextId = 1;
        foreach (var v in initial) nodes.Add(new ListNodeView(nextId++, v));

        var steps = new List<Step>();
        var output = new List<string>();
        var counters = new Dictionary<string, int> { ["length"] = nodes.Count, ["hops"] = 0 };
        string? currentOp = null;

        void Add(string action, int line, string narration, Dictionary<string, int>? extra = null,
            Dictionary<int, string>? marks = null, ListNodeView? detached = null, int? detachedAt = null,
            string? note = null, ListNodeView? removed = null, int? x = null, bool predictable = false)
        {
            counters["length"] = nodes.Count;
            var ptrs = new Dictionary<string, int>();
            if (nodes.Count > 0)
            {
                ptrs["head"] = 0;
                ptrs["tail"] = nodes.Count - 1;
            }
            foreach (var (k, v) in extra ?? []) ptrs[k] = v;

            steps.Add(new Step
            {
                Index = steps.Count,
                Action = action,
                Targets = [],
                CodeLine = line,
                Variables = new Dictionary<string, object?>
                {
                    ["head"] = nodes.Count > 0 ? nodes[0].Value : null,
                    ["tail"] = nodes.Count > 0 ? nodes[^1].Value : null,
                    ["cur"] = ptrs.TryGetValue("cur", out var c) && c < nodes.Count ? nodes[c].Value : null,
                    ["x"] = x,
                    ["length"] = nodes.Count,
                },
                State = new ListVariantState(kind, nodes.ToArray(), ptrs,
                    (marks ?? []).ToDictionary(kv => kv.Key.ToString(CultureInfo.InvariantCulture), kv => kv.Value),
                    detached, detachedAt, note, removed, output.ToArray(), currentOp),
                Counters = new Dictionary<string, int>(counters),
                Narration = narration,
                Predictable = predictable,
            });
        }

        static string S(int v) => v.ToString(CultureInfo.InvariantCulture);
        static Dictionary<int, string> Visited(int upTo) => Enumerable.Range(0, Math.Max(upTo, 0)).ToDictionary(i => i, _ => "visited");
        string Seq() => nodes.Count == 0 ? "empty"
            : string.Join(doubly ? " ⇄ " : " → ", nodes.Select(n => n.Value)) + (doubly ? "" : $" → back to {nodes[0].Value}");

        Add("start", 0, nodes.Count == 0
            ? $"An empty {(doubly ? "doubly linked" : "circular linked")} list: head and tail are null."
            : doubly
                ? $"A doubly linked list of {nodes.Count} nodes. Each node links to the next one and back to the previous one; head.prev and tail.next are null."
                : $"A circular list of {nodes.Count} nodes. There is no null at the end: tail.next points back to head.");

        foreach (var op in ops)
        {
            currentOp = op.ToString();
            switch (op.Name)
            {
                case "addFirst": AddFirst(op.Value!.Value); break;
                case "addLast": AddLast(op.Value!.Value); break;
                case "removeFirst": RemoveFirst(); break;
                case "removeLast": RemoveLast(); break;
                case "remove": Remove(op.Value!.Value); break;
                case "find": Find(op.Value!.Value); break;
                default: Walk(); break;
            }
        }

        currentOp = null;
        Add("done", 0, nodes.Count == 0 ? "Done. The list is empty." : $"Done. The list is {Seq()}.");
        return steps;

        bool Empty(string what, int line)
        {
            if (nodes.Count > 0) return false;
            output.Add("empty");
            Add("empty", line, $"{what}: the list is empty, so there is nothing to remove.", predictable: true);
            return true;
        }

        void AddFirst(int x)
        {
            var node = new ListNodeView(nextId++, x);
            if (doubly)
            {
                Add("create", DAddFirst, nodes.Count == 0
                        ? $"addFirst {x}: create a node. The list is empty, so its next is null."
                        : $"addFirst {x}: create a node and point its next at the current head ({nodes[0].Value}).",
                    detached: node, detachedAt: 0, note: $"prev → null · next → {(nodes.Count == 0 ? "null" : S(nodes[0].Value))}", x: x);
                var oldHead = nodes.Count > 0 ? nodes[0].Value : (int?)null;
                nodes.Insert(0, node);
                Add("link", DAddFirstLink, oldHead is { } h
                        ? $"{h}.prev ← {x}, then head ← {x}. Two links change, no walking: O(1)."
                        : $"The list was empty, so head and tail both point to {x}.",
                    marks: new() { [0] = "new" }, x: x);
            }
            else
            {
                Add("create", CAddFirst, $"addFirst {x}: create a node.", detached: node, detachedAt: 0,
                    note: nodes.Count == 0 ? "next → itself" : $"next → {nodes[0].Value} (tail.next)", x: x);
                nodes.Insert(0, node);
                Add("link", nodes.Count == 1 ? CAddFirst : CAddFirstLink, nodes.Count == 1
                        ? $"It is the only node, so its next points to itself and tail ← {x}."
                        : $"tail ({nodes[^1].Value}).next ← {x}, so {x} is the new head. The circle is closed again.",
                    marks: new() { [0] = "new" }, x: x);
            }
        }

        void AddLast(int x)
        {
            var node = new ListNodeView(nextId++, x);
            if (doubly)
            {
                Add("create", DAddLast, nodes.Count == 0
                        ? $"addLast {x}: create a node. The list is empty, so its prev is null."
                        : $"addLast {x}: create a node and point its prev at the tail ({nodes[^1].Value}). tail gives the last node directly, no walk.",
                    detached: node, detachedAt: nodes.Count, note: $"prev → {(nodes.Count == 0 ? "null" : S(nodes[^1].Value))} · next → null", x: x);
                var oldTail = nodes.Count > 0 ? nodes[^1].Value : (int?)null;
                nodes.Add(node);
                Add("link", DAddLastLink, oldTail is { } t
                        ? $"{t}.next ← {x}, then tail ← {x}. O(1)."
                        : $"The list was empty, so head and tail both point to {x}.",
                    marks: new() { [nodes.Count - 1] = "new" }, x: x);
            }
            else
            {
                Add("create", CAddLast, $"addLast {x}: link it in exactly like addFirst (between tail and head)…",
                    detached: node, detachedAt: nodes.Count, note: nodes.Count == 0 ? "next → itself" : $"next → {nodes[0].Value} (head)", x: x);
                nodes.Add(node);
                Add("link", CAddLast, nodes.Count == 1
                        ? $"…it is the only node, pointing to itself, and tail ← {x}."
                        : $"…then move tail to {x}. Now {x} is last and its next is head ({nodes[0].Value}). O(1).",
                    marks: new() { [nodes.Count - 1] = "new" }, x: x);
            }
        }

        void RemoveFirst()
        {
            if (Empty("removeFirst", doubly ? DRemFirst : CRemFirst)) return;
            var gone = nodes[0];
            Add("mark", doubly ? DRemFirst : CRemFirst, doubly
                    ? $"removeFirst: head ({gone.Value}) is removed; head moves to head.next."
                    : $"removeFirst: the head is tail.next ({gone.Value}).",
                marks: new() { [0] = "removing" }, predictable: true);
            nodes.RemoveAt(0);
            output.Add(S(gone.Value));
            Add("unlink", doubly ? DRemFirstFix : CRemFirstFix, nodes.Count == 0
                    ? $"{gone.Value} was the only node: head and tail are now null. Returns {gone.Value}."
                    : doubly
                        ? $"head ← {nodes[0].Value} and {nodes[0].Value}.prev ← null. Returns {gone.Value}."
                        : $"tail ({nodes[^1].Value}).next ← {nodes[0].Value}, skipping {gone.Value}. Returns {gone.Value}.",
                removed: gone);
        }

        void RemoveLast()
        {
            if (Empty("removeLast", doubly ? DRemLast : CRemLastWalk)) return;
            var last = nodes.Count - 1;
            var gone = nodes[last];
            if (doubly)
            {
                Add("mark", DRemLast, last == 0
                        ? $"removeLast: the tail ({gone.Value}) is also the head."
                        : $"removeLast: tail.prev is {nodes[last - 1].Value}, so the new tail is known at once. No walk needed.",
                    marks: new() { [last] = "removing" }, predictable: true);
                nodes.RemoveAt(last);
                output.Add(S(gone.Value));
                Add("unlink", DRemLastFix, nodes.Count == 0
                        ? $"The list is now empty. Returns {gone.Value}."
                        : $"tail ← {nodes[^1].Value} and {nodes[^1].Value}.next ← null. Returns {gone.Value}. O(1).",
                    removed: gone);
                return;
            }

            if (last == 0)
            {
                Add("mark", CRemLastWalk, $"removeLast: {gone.Value} is the only node.", marks: new() { [0] = "removing" }, predictable: true);
                nodes.RemoveAt(0);
                output.Add(S(gone.Value));
                Add("unlink", CRemLastFix, $"The list is now empty. Returns {gone.Value}.", removed: gone);
                return;
            }

            // Singly links: the node before tail can only be found by walking round from head.
            for (var cur = 0; cur < last; cur++)
            {
                if (cur > 0) counters["hops"]++;
                var marks = Visited(cur);
                marks[cur] = "active";
                marks[last] = "removing";
                Add("walk", CRemLastWalk, cur + 1 == last
                        ? $"cur = {nodes[cur].Value} and cur.next is tail: stop here."
                        : $"cur = {nodes[cur].Value}; cur.next isn't tail, keep walking. (Only next links, so this is O(n).)",
                    extra: new() { ["cur"] = cur }, marks: marks, predictable: true);
            }
            nodes.RemoveAt(last);
            output.Add(S(gone.Value));
            Add("unlink", CRemLastFix, $"{nodes[^1].Value}.next ← head ({nodes[0].Value}) and tail ← {nodes[^1].Value}. Returns {gone.Value}.",
                removed: gone);
        }

        void Remove(int x)
        {
            if (nodes.Count == 0)
            {
                output.Add("not found");
                Add("notFound", doubly ? DRemWalk : CRemove, $"remove {x}: the list is empty.", x: x);
                return;
            }

            for (var cur = 0; cur < nodes.Count; cur++)
            {
                if (cur > 0) counters["hops"]++;
                var marks = Visited(cur);
                marks[cur] = "active";
                Add("compare", doubly ? DRemWalk : CRemove, $"remove {x}: is {nodes[cur].Value} equal to {x}?",
                    extra: new() { ["cur"] = cur }, marks: marks, x: x, predictable: true);
                if (nodes[cur].Value != x) continue;

                var gone = nodes[cur];
                var before = cur > 0 ? nodes[cur - 1].Value : (int?)null;
                var after = cur < nodes.Count - 1 ? nodes[cur + 1].Value : (int?)null;
                nodes.RemoveAt(cur);
                output.Add($"removed {x}");
                string how;
                if (nodes.Count == 0) how = "It was the only node: the list is now empty.";
                else if (doubly)
                    how = (before, after) switch
                    {
                        (null, { } a) => $"It was the head: head ← {a} and {a}.prev ← null.",
                        ({ } b, null) => $"It was the tail: tail ← {b} and {b}.next ← null.",
                        ({ } b, { } a) => $"{b}.next ← {a} and {a}.prev ← {b}: both neighbours now skip {x}.",
                        _ => "",
                    };
                else
                    how = before is null
                        ? $"It was the head: tail.next ← {nodes[0].Value}."
                        : after is null
                            ? $"It was the tail: {before}.next ← head ({nodes[0].Value}) and tail ← {before}."
                            : $"{before}.next ← {after}, skipping {x}.";
                Add("unlink", doubly ? DRemUnlink : CRemove, $"Yes. {how}", removed: gone, x: x);
                return;
            }

            output.Add("not found");
            Add("notFound", doubly ? DRemWalk : CRemove, doubly
                    ? $"cur reached null: {x} isn't in the list."
                    : $"Back at the head without finding {x}: it isn't in the list.",
                marks: Visited(nodes.Count), x: x);
        }

        void Find(int x)
        {
            for (var cur = 0; cur < nodes.Count; cur++)
            {
                if (cur > 0) counters["hops"]++;
                var marks = Visited(cur);
                marks[cur] = "active";
                Add("compare", doubly ? DFind : CFind, $"find {x}: is {nodes[cur].Value} equal to {x}?",
                    extra: new() { ["cur"] = cur }, marks: marks, x: x, predictable: true);
                if (nodes[cur].Value == x)
                {
                    marks[cur] = "found";
                    output.Add($"found at {cur}");
                    Add("found", doubly ? DFind : CFind, $"Yes: {x} is at position {cur}.", extra: new() { ["cur"] = cur }, marks: marks, x: x);
                    return;
                }
            }

            output.Add("not found");
            Add("notFound", doubly ? DFind : CNotFound, doubly
                    ? $"cur reached null: {x} isn't in the list."
                    : $"cur.next is head again: we went all the way round, so {x} isn't in the list. (Without this check the loop would never end.)",
                marks: Visited(nodes.Count), x: x);
        }

        void Walk()
        {
            if (nodes.Count == 0)
            {
                output.Add("empty");
                Add("empty", doubly ? DBack : CTraverse, "The list is empty: nothing to visit.");
                return;
            }

            var order = doubly ? Enumerable.Range(0, nodes.Count).Reverse().ToArray() : Enumerable.Range(0, nodes.Count).ToArray();
            var seen = new Dictionary<int, string>();
            foreach (var cur in order)
            {
                if (seen.Count > 0) counters["hops"]++;
                var marks = new Dictionary<int, string>(seen) { [cur] = "active" };
                Add("visit", doubly ? DBack : CTraverse, doubly
                        ? seen.Count == 0 ? $"backward: start at tail ({nodes[cur].Value}) and follow prev links." : $"cur ← cur.prev: visit {nodes[cur].Value}."
                        : seen.Count == 0 ? $"traverse: start at head ({nodes[cur].Value})." : $"cur ← cur.next: visit {nodes[cur].Value}.",
                    extra: new() { ["cur"] = cur }, marks: marks, predictable: seen.Count > 0);
                seen[cur] = "visited";
            }

            var text = string.Join(" ", order.Select(i => nodes[i].Value));
            output.Add(text);
            Add("walked", doubly ? DBack : CTraverse, doubly
                    ? $"head.prev is null: stop. Backward order: {text}. A singly linked list can't do this without extra memory."
                    : $"cur.next is head again: stop, every node was visited once. Order: {text}.",
                marks: seen);
        }
    }
}
