using System.Globalization;
using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>A node as drawn; <paramref name="Id"/> stays the same across steps so the renderer can animate it.</summary>
public sealed record TreeNodeView(int Id, int Value, int? Left, int? Right);

/// <summary>
/// Snapshot for the tree renderer. The client lays nodes out itself (x = in-order position, y = depth).
/// </summary>
/// <param name="Nodes">Every node in the tree.</param>
/// <param name="Root">Id of the root; null for an empty tree.</param>
/// <param name="Marks">Node id → <c>active</c>, <c>path</c>, <c>visited</c>, <c>onStack</c>, <c>found</c>, <c>new</c>, <c>succ</c>, <c>removing</c>.</param>
/// <param name="Pointers">Variable name (<c>cur</c>, <c>parent</c>, <c>s</c>) → node id.</param>
/// <param name="Pending">A value travelling down the tree (insert / search / delete target).</param>
/// <param name="Aux">Helper structure shown under the tree: the call stack or the queue (values).</param>
/// <param name="AuxLabel"><c>Call stack</c> or <c>Queue</c>; null when there is none.</param>
/// <param name="Visit">Values in the order they were visited (traversals).</param>
/// <param name="Output">Results so far (BST operations).</param>
/// <param name="CurrentOp">The operation being run.</param>
public sealed record TreeState(
    IReadOnlyList<TreeNodeView> Nodes,
    int? Root,
    IReadOnlyDictionary<string, string> Marks,
    IReadOnlyDictionary<string, int> Pointers,
    int? Pending,
    IReadOnlyList<int> Aux,
    string? AuxLabel,
    IReadOnlyList<int> Visit,
    IReadOnlyList<string> Output,
    string? CurrentOp);

/// <summary>A mutable binary search tree that can snapshot itself as <see cref="TreeNodeView"/>s.</summary>
internal sealed class TreeModel
{
    public sealed class Node(int id, int value)
    {
        public int Id { get; } = id;
        public int Value { get; set; } = value;
        public Node? Left { get; set; }
        public Node? Right { get; set; }
    }

    private int _nextId = 1;
    public Node? Root { get; set; }

    public Node NewNode(int value) => new(_nextId++, value);

    /// <summary>Plain BST insert without steps (used to build the starting tree). Duplicates are ignored.</summary>
    public void Insert(int value)
    {
        if (Root is null) { Root = NewNode(value); return; }
        var cur = Root;
        while (true)
        {
            if (value == cur.Value) return;
            if (value < cur.Value)
            {
                if (cur.Left is null) { cur.Left = NewNode(value); return; }
                cur = cur.Left;
            }
            else
            {
                if (cur.Right is null) { cur.Right = NewNode(value); return; }
                cur = cur.Right;
            }
        }
    }

    public bool Contains(int value)
    {
        var cur = Root;
        while (cur is not null && cur.Value != value) cur = value < cur.Value ? cur.Left : cur.Right;
        return cur is not null;
    }

    /// <summary>Plain BST delete (successor for two children), mirroring the stepped version.</summary>
    public void Delete(int value)
    {
        Node? parent = null, cur = Root;
        while (cur is not null && cur.Value != value) { parent = cur; cur = value < cur.Value ? cur.Left : cur.Right; }
        if (cur is null) return;
        if (cur.Left is not null && cur.Right is not null)
        {
            Node sParent = cur, s = cur.Right;
            while (s.Left is not null) { sParent = s; s = s.Left; }
            cur.Value = s.Value;
            Relink(sParent, s, s.Right);
            return;
        }
        Relink(parent, cur, cur.Left ?? cur.Right);
    }

    public void Relink(Node? parent, Node child, Node? replacement)
    {
        if (parent is null) Root = replacement;
        else if (parent.Left == child) parent.Left = replacement;
        else parent.Right = replacement;
    }

    public int Count => All().Count();

    /// <summary>Levels from root to the deepest leaf (0 for an empty tree).</summary>
    public int Height => HeightOf(Root);

    private static int HeightOf(Node? n) => n is null ? 0 : 1 + Math.Max(HeightOf(n.Left), HeightOf(n.Right));

    public IEnumerable<Node> All()
    {
        var stack = new Stack<Node>();
        if (Root is not null) stack.Push(Root);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            yield return n;
            if (n.Right is not null) stack.Push(n.Right);
            if (n.Left is not null) stack.Push(n.Left);
        }
    }

    public TreeNodeView[] Snapshot() =>
        All().Select(n => new TreeNodeView(n.Id, n.Value, n.Left?.Id, n.Right?.Id)).ToArray();
}

/// <summary>Records tree steps; keeps generators to the algorithm itself.</summary>
internal sealed class TreeStepBuilder(TreeModel tree, string? auxLabel = null)
{
    public List<Step> Steps { get; } = [];
    public Dictionary<string, int> Counters { get; } = new();
    public List<int> Visit { get; } = [];
    public List<string> Output { get; } = [];
    public List<int> Aux { get; } = [];
    public string? CurrentOp { get; set; }

    public void Add(string action, int line, string narration, Dictionary<string, object?> variables,
        Dictionary<TreeModel.Node, string>? marks = null, Dictionary<string, TreeModel.Node?>? pointers = null,
        int? pending = null, int[]? targets = null, bool predictable = false)
    {
        Steps.Add(new Step
        {
            Index = Steps.Count,
            Action = action,
            Targets = targets ?? [],
            CodeLine = line,
            Variables = variables,
            State = new TreeState(
                tree.Snapshot(),
                tree.Root?.Id,
                (marks ?? []).ToDictionary(kv => kv.Key.Id.ToString(CultureInfo.InvariantCulture), kv => kv.Value),
                (pointers ?? []).Where(kv => kv.Value is not null).ToDictionary(kv => kv.Key, kv => kv.Value!.Id),
                pending,
                Aux.ToArray(),
                auxLabel,
                Visit.ToArray(),
                Output.ToArray(),
                CurrentOp),
            Counters = new Dictionary<string, int>(Counters),
            Narration = narration,
            Predictable = predictable,
        });
    }
}

/// <summary>Input rules shared by the tree topics.</summary>
public static class TreeInput
{
    public const int MaxNodes = 15;
    public const int MaxLevels = 6;

    internal static ValidationResult ReadValues(JsonElement input, string field, int maxCount, bool allowEmpty, out int[] values)
    {
        values = [];
        if (input.ValueKind != JsonValueKind.Object || !input.TryGetProperty(field, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return ValidationResult.Fail("Enter the starting values as a list of numbers.");
        if (arr.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out _)))
            return ValidationResult.Fail("Use whole numbers only.");
        values = arr.EnumerateArray().Select(e => e.GetInt32()).ToArray();
        if (values.Length == 0 && !allowEmpty) return ValidationResult.Fail("Enter at least one number.");
        if (values.Length > maxCount) return ValidationResult.Fail($"Use at most {maxCount} starting values.");
        if (values.Any(v => v is < ArrayInput.MinValue or > ArrayInput.MaxValue))
            return ValidationResult.Fail($"Values must be from {ArrayInput.MinValue} to {ArrayInput.MaxValue}.");
        if (values.Distinct().Count() != values.Length)
            return ValidationResult.Fail("Each value can appear only once in a search tree.");
        return ValidationResult.Ok;
    }

    internal static ValidationResult CheckShape(TreeModel tree) =>
        tree.Count > MaxNodes ? ValidationResult.Fail($"Keep the tree to {MaxNodes} nodes or fewer so it fits on screen.")
        : tree.Height > MaxLevels ? ValidationResult.Fail(
            $"That order makes the tree more than {MaxLevels} levels tall. Start with a middle value and mix small and large ones.")
        : ValidationResult.Ok;

    internal static TreeModel Build(IEnumerable<int> values)
    {
        var tree = new TreeModel();
        foreach (var v in values) tree.Insert(v);
        return tree;
    }

    internal static string S(int v) => v.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Binary search tree (SRS §3.2.1): insert, search and delete (leaf, one child, two children via the in-order successor).
/// Input: <c>{ "initial": [50, 30, 70], "ops": [ { "op": "insert", "value": 60 }, { "op": "delete", "value": 30 } ] }</c>.
/// </summary>
public sealed class BstGenerator : IStepGenerator
{
    public const int MaxInitial = 12;
    public const int MaxOps = 6;

    public string TopicKey => "dsa.trees.bst";

    public static readonly IReadOnlyDictionary<string, OpShape> Shapes = new Dictionary<string, OpShape>
    {
        ["insert"] = new(NeedsValue: true),
        ["search"] = new(NeedsValue: true),
        ["delete"] = new(NeedsValue: true),
    };

    private const int LInsRoot = 1, LInsStart = 2, LInsDup = 3, LInsLeft = 4, LInsRight = 5,
        LSearch = 6, LSearchCmp = 7, LSearchMove = 8, LSearchNone = 9,
        LDelFind = 10, LDelSimple = 11, LDelSucc = 12, LDelCopy = 13;

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "insert(x): if root = null: root ← new Node(x); return",
                "  cur ← root; repeat:",
                "    if x = cur.value: return  (no duplicates)",
                "    if x < cur.value: if cur.left = null: cur.left ← new Node(x); return; else cur ← cur.left",
                "    else: if cur.right = null: cur.right ← new Node(x); return; else cur ← cur.right",
                "search(x): cur ← root",
                "  while cur ≠ null: if x = cur.value: return cur",
                "    cur ← (x < cur.value) ? cur.left : cur.right",
                "  return null",
                "delete(x): find x like search, remembering parent",
                "  if node has 0 or 1 child: parent's link ← that child (or null)",
                "  else: s ← leftmost node of node.right  (in-order successor)",
                "    node.value ← s.value; unlink s (it has no left child)",
            ],
            ["java"] =
            [
                "void insert(int x) { if (root == null) { root = new Node(x); return; }",
                "  Node cur = root; while (true) {",
                "    if (x == cur.value) return;",
                "    if (x < cur.value) { if (cur.left == null) { cur.left = new Node(x); return; } cur = cur.left; }",
                "    else { if (cur.right == null) { cur.right = new Node(x); return; } cur = cur.right; } } }",
                "Node search(int x) { Node cur = root;",
                "  while (cur != null) { if (x == cur.value) return cur;",
                "    cur = x < cur.value ? cur.left : cur.right; }",
                "  return null; }",
                "void delete(int x) { Node parent = null, node = root; /* walk down as in search */",
                "  if (node.left == null || node.right == null) relink(parent, node, node.left != null ? node.left : node.right);",
                "  else { Node s = node.right; while (s.left != null) s = s.left;",
                "    node.value = s.value; /* unlink s: its parent takes s.right */ } }",
            ],
            ["csharp"] =
            [
                "void Insert(int x) { if (root == null) { root = new Node(x); return; }",
                "  var cur = root; while (true) {",
                "    if (x == cur.Value) return;",
                "    if (x < cur.Value) { if (cur.Left == null) { cur.Left = new Node(x); return; } cur = cur.Left; }",
                "    else { if (cur.Right == null) { cur.Right = new Node(x); return; } cur = cur.Right; } } }",
                "Node? Search(int x) { var cur = root;",
                "  while (cur != null) { if (x == cur.Value) return cur;",
                "    cur = x < cur.Value ? cur.Left : cur.Right; }",
                "  return null; }",
                "void Delete(int x) { Node? parent = null, node = root; /* walk down as in Search */",
                "  if (node.Left == null || node.Right == null) Relink(parent, node, node.Left ?? node.Right);",
                "  else { var s = node.Right; while (s.Left != null) s = s.Left;",
                "    node.Value = s.Value; /* unlink s: its parent takes s.Right */ } }",
            ],
        };

    public ValidationResult Validate(JsonElement input)
    {
        var r = OpsInput.Validate(input, Shapes, MaxOps, out var ops);
        if (!r.IsValid) return r;
        r = TreeInput.ReadValues(input, "initial", MaxInitial, allowEmpty: true, out var initial);
        if (!r.IsValid) return r;

        var tree = TreeInput.Build(initial);
        r = TreeInput.CheckShape(tree);
        if (!r.IsValid) return r;
        foreach (var op in ops)
        {
            if (op.Name == "insert") tree.Insert(op.Value!.Value);
            else if (op.Name == "delete") tree.Delete(op.Value!.Value);
            r = TreeInput.CheckShape(tree);
            if (!r.IsValid) return r;
        }
        return ValidationResult.Ok;
    }

    public StepSequence Generate(JsonElement input)
    {
        var r = Validate(input);
        if (!r.IsValid) throw new ArgumentException(r.Errors[0]);
        TreeInput.ReadValues(input, "initial", MaxInitial, true, out var initial);
        return new StepSequence
        {
            TopicKey = TopicKey,
            InputHash = InputHash.Of(TopicKey, input),
            Steps = BuildSteps(initial, OpsInput.Read(input, Shapes, MaxOps)),
            Code = Code,
        };
    }

    public static List<Step> BuildSteps(int[] initial, IReadOnlyList<Op> ops)
    {
        var tree = TreeInput.Build(initial);
        var b = new TreeStepBuilder(tree);
        b.Counters["nodes"] = tree.Count;
        b.Counters["comparisons"] = 0;
        b.Counters["height"] = tree.Height;

        Dictionary<string, object?> Vars(int? x = null, TreeModel.Node? cur = null) =>
            new() { ["x"] = x, ["cur"] = cur?.Value, ["root"] = tree.Root?.Value, ["nodes"] = tree.Count };

        void Sync()
        {
            b.Counters["nodes"] = tree.Count;
            b.Counters["height"] = tree.Height;
        }

        b.Add("start", 0, tree.Root is null
            ? "An empty binary search tree."
            : $"A binary search tree with {tree.Count} nodes. Every value in a node's left subtree is smaller, and every value in its right subtree is larger.",
            Vars());

        foreach (var op in ops)
        {
            b.CurrentOp = op.ToString();
            var x = op.Value!.Value;
            switch (op.Name)
            {
                case "insert": Insert(x); break;
                case "search": Search(x); break;
                default: Delete(x); break;
            }
            Sync();
        }

        b.CurrentOp = null;
        b.Add("done", 0, tree.Root is null
            ? "Done. The tree is empty."
            : $"Done. {tree.Count} nodes, {tree.Height} level{(tree.Height == 1 ? "" : "s")}. An in-order walk would list them sorted.",
            Vars());
        return b.Steps;

        Dictionary<TreeModel.Node, string> PathMarks(List<TreeModel.Node> path, TreeModel.Node? active, string kind = "active")
        {
            var marks = path.ToDictionary(n => n, _ => "path");
            if (active is not null) marks[active] = kind;
            return marks;
        }

        void Insert(int x)
        {
            if (tree.Root is null)
            {
                tree.Root = tree.NewNode(x);
                Sync();
                b.Add("insertRoot", LInsRoot, $"insert {x}: the tree is empty, so {x} becomes the root.", Vars(x),
                    marks: new() { [tree.Root] = "new" }, targets: [tree.Root.Id]);
                return;
            }

            var cur = tree.Root;
            var path = new List<TreeModel.Node>();
            b.Add("start", LInsStart, $"insert {x}: start at the root ({cur.Value}).", Vars(x, cur),
                marks: PathMarks(path, cur), pointers: new() { ["cur"] = cur }, pending: x);
            while (true)
            {
                b.Counters["comparisons"]++;
                if (x == cur.Value)
                {
                    b.Output.Add($"{x} already there");
                    b.Add("duplicate", LInsDup, $"{x} = {cur.Value}: it is already in the tree, so nothing is added.",
                        Vars(x, cur), marks: PathMarks(path, cur, "found"), pointers: new() { ["cur"] = cur }, pending: x,
                        targets: [cur.Id], predictable: true);
                    return;
                }

                var left = x < cur.Value;
                var next = left ? cur.Left : cur.Right;
                var side = left ? "left" : "right";
                var line = left ? LInsLeft : LInsRight;
                if (next is null)
                {
                    var node = tree.NewNode(x);
                    if (left) cur.Left = node; else cur.Right = node;
                    Sync();
                    b.Output.Add($"inserted {x}");
                    var marks = PathMarks(path, cur, "path");
                    marks[node] = "new";
                    b.Add("insert", line,
                        $"{x} {(left ? "<" : ">")} {cur.Value} and {cur.Value}.{side} is empty, so {x} becomes its {side} child.",
                        Vars(x, cur), marks: marks, pointers: new() { ["cur"] = cur }, targets: [node.Id]);
                    return;
                }

                path.Add(cur);
                b.Add("move", line, $"{x} {(left ? "<" : ">")} {cur.Value}: go {side} to {next.Value}.",
                    Vars(x, next), marks: PathMarks(path, next), pointers: new() { ["cur"] = next }, pending: x,
                    targets: [next.Id], predictable: true);
                cur = next;
            }
        }

        void Search(int x)
        {
            var cur = tree.Root;
            var path = new List<TreeModel.Node>();
            if (cur is null)
            {
                b.Output.Add("not found");
                b.Add("notFound", LSearchNone, $"search {x}: the tree is empty, so {x} isn't there.", Vars(x));
                return;
            }

            b.Add("start", LSearch, $"search {x}: start at the root ({cur.Value}).", Vars(x, cur),
                marks: PathMarks(path, cur), pointers: new() { ["cur"] = cur }, pending: x);
            while (cur is not null)
            {
                b.Counters["comparisons"]++;
                if (x == cur.Value)
                {
                    b.Output.Add($"found {x}");
                    b.Add("found", LSearchCmp,
                        $"{x} = {cur.Value}: found after {path.Count + 1} comparison{(path.Count == 0 ? "" : "s")}. Each step down skipped a whole subtree.",
                        Vars(x, cur), marks: PathMarks(path, cur, "found"), pointers: new() { ["cur"] = cur }, targets: [cur.Id],
                        predictable: true);
                    return;
                }

                var left = x < cur.Value;
                var next = left ? cur.Left : cur.Right;
                path.Add(cur);
                if (next is null)
                {
                    b.Output.Add("not found");
                    b.Add("notFound", LSearchNone,
                        $"{x} {(left ? "<" : ">")} {cur.Value} but {cur.Value}.{(left ? "left" : "right")} is null: {x} is not in the tree.",
                        Vars(x), marks: PathMarks(path, null), pending: x, predictable: true);
                    return;
                }

                b.Add("move", LSearchMove, $"{x} {(left ? "<" : ">")} {cur.Value}: go {(left ? "left" : "right")} to {next.Value}.",
                    Vars(x, next), marks: PathMarks(path, next), pointers: new() { ["cur"] = next }, pending: x,
                    targets: [next.Id], predictable: true);
                cur = next;
            }
        }

        void Delete(int x)
        {
            TreeModel.Node? parent = null, cur = tree.Root;
            var path = new List<TreeModel.Node>();
            if (cur is null)
            {
                b.Output.Add("not found");
                b.Add("notFound", LDelFind, $"delete {x}: the tree is empty.", Vars(x));
                return;
            }

            b.Add("start", LDelFind, $"delete {x}: first find it, starting at the root ({cur.Value}).", Vars(x, cur),
                marks: PathMarks(path, cur), pointers: new() { ["cur"] = cur }, pending: x);
            while (cur is not null && cur.Value != x)
            {
                b.Counters["comparisons"]++;
                var left = x < cur.Value;
                var next = left ? cur.Left : cur.Right;
                path.Add(cur);
                if (next is null)
                {
                    b.Output.Add("not found");
                    b.Add("notFound", LDelFind, $"{x} {(left ? "<" : ">")} {cur.Value} but there is no {(left ? "left" : "right")} child: {x} isn't in the tree.",
                        Vars(x), marks: PathMarks(path, null), pending: x, predictable: true);
                    return;
                }

                b.Add("move", LDelFind, $"{x} {(left ? "<" : ">")} {cur.Value}: go {(left ? "left" : "right")} to {next.Value}.",
                    Vars(x, next), marks: PathMarks(path, next), pointers: new() { ["cur"] = next, ["parent"] = cur }, pending: x,
                    targets: [next.Id], predictable: true);
                parent = cur;
                cur = next;
            }

            b.Counters["comparisons"]++;
            var node = cur!;
            var children = (node.Left is null ? 0 : 1) + (node.Right is null ? 0 : 1);
            if (children < 2)
            {
                var child = node.Left ?? node.Right;
                b.Add("found", LDelSimple, children == 0
                        ? $"Found {x}. It is a leaf (no children), so it can simply be removed."
                        : $"Found {x}. It has one child ({child!.Value}), so that child takes its place.",
                    Vars(x, node), marks: PathMarks(path, node, "removing"), pointers: new() { ["cur"] = node, ["parent"] = parent },
                    targets: [node.Id], predictable: true);
                var side = parent is null ? null : parent.Left == node ? "left" : "right";
                tree.Relink(parent, node, child);
                Sync();
                b.Output.Add($"deleted {x}");
                var marks = new Dictionary<TreeModel.Node, string>();
                if (child is not null) marks[child] = "new";
                var target = child is null ? "null" : TreeInput.S(child.Value);
                b.Add("unlink", LDelSimple, parent is null
                        ? (child is null ? "It was the only node: the tree is now empty." : $"It was the root, so {child.Value} is the new root.")
                        : $"{parent.Value}.{side} now points to {target}, so {x} is gone.",
                    Vars(x), marks: marks);
                return;
            }

            // Two children: find the in-order successor (leftmost of the right subtree).
            b.Add("found", LDelSucc,
                $"Found {x}. It has two children, so replace its value with the next larger value: the leftmost node of its right subtree.",
                Vars(x, node), marks: PathMarks(path, node, "removing"), pointers: new() { ["cur"] = node }, targets: [node.Id], predictable: true);
            TreeModel.Node sParent = node, s = node.Right!;
            var sPath = new List<TreeModel.Node>();
            while (true)
            {
                var marks = sPath.ToDictionary(n => n, _ => "path");
                marks[node] = "removing";
                marks[s] = "succ";
                b.Add("succ", LDelSucc, s.Left is null
                        ? $"{s.Value} has no left child, so it is the successor."
                        : $"{s.Value} has a left child; keep going left.",
                    Vars(x, s), marks: marks, pointers: new() { ["cur"] = node, ["s"] = s }, targets: [s.Id], predictable: s.Left is not null);
                if (s.Left is null) break;
                sPath.Add(s);
                sParent = s;
                s = s.Left;
            }

            var succValue = s.Value;
            node.Value = succValue;
            var copied = new Dictionary<TreeModel.Node, string> { [node] = "new", [s] = "removing" };
            b.Add("copy", LDelCopy, $"Copy {succValue} into the node that held {x}. Now {succValue} appears twice, so remove the old successor node.",
                Vars(x, node), marks: copied, pointers: new() { ["cur"] = node, ["s"] = s }, targets: [node.Id, s.Id]);
            tree.Relink(sParent, s, s.Right);
            Sync();
            b.Output.Add($"deleted {x}");
            b.Add("unlink", LDelCopy, s.Right is null
                    ? $"The old {succValue} node was a leaf, so it is removed. {x} is gone and the tree is still in order."
                    : $"The old {succValue} node's right child ({s.Right.Value}) takes its place. {x} is gone and the tree is still in order.",
                Vars(x, node), marks: new() { [node] = "new" });
        }
    }
}

/// <summary>
/// Binary tree traversals (SRS §3.2.1): pre-order, in-order, post-order (recursive, with the call stack)
/// and level-order (with a queue). The tree is a BST built from the given values in order.
/// Input: <c>{ "values": [50, 30, 70, 20, 40], "order": "inorder" }</c>.
/// </summary>
public sealed class TraversalGenerator : IStepGenerator
{
    public static readonly string[] Orders = ["preorder", "inorder", "postorder", "levelorder"];

    public string TopicKey => "dsa.trees.traversal";

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> CodeFor(string order) => order switch
    {
        "levelorder" => new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "levelOrder(root): q ← empty queue; q.enqueue(root)",
                "  while q is not empty:",
                "    node ← q.dequeue(); visit(node)",
                "    if node.left ≠ null: q.enqueue(node.left)",
                "    if node.right ≠ null: q.enqueue(node.right)",
            ],
            ["java"] =
            [
                "void levelOrder(Node root) { Queue<Node> q = new ArrayDeque<>(); q.add(root);",
                "  while (!q.isEmpty()) {",
                "    Node node = q.remove(); visit(node);",
                "    if (node.left != null) q.add(node.left);",
                "    if (node.right != null) q.add(node.right); } }",
            ],
            ["csharp"] =
            [
                "void LevelOrder(Node root) { var q = new Queue<Node>(); q.Enqueue(root);",
                "  while (q.Count > 0) {",
                "    var node = q.Dequeue(); Visit(node);",
                "    if (node.Left != null) q.Enqueue(node.Left);",
                "    if (node.Right != null) q.Enqueue(node.Right); } }",
            ],
        },
        _ => Recursive(order),
    };

    private static Dictionary<string, IReadOnlyList<string>> Recursive(string order)
    {
        // Lines 3–5 are visit / left / right in this order's sequence; line 1 is the call, line 2 the null check.
        string[] Body(string visit, string left, string right) => order switch
        {
            "preorder" => [visit, left, right],
            "inorder" => [left, visit, right],
            _ => [left, right, visit],
        };
        var camel = order[..^5] + "Order";                           // inOrder
        var pascal = char.ToUpperInvariant(camel[0]) + camel[1..];   // InOrder

        return new()
        {
            ["pseudo"] = [$"{camel}(node):", "  if node = null: return",
                ..Body("  visit(node)", $"  {camel}(node.left)", $"  {camel}(node.right)")],
            ["java"] = [$"void {camel}(Node node) {{", "  if (node == null) return;",
                ..Body("  visit(node);", $"  {camel}(node.left);", $"  {camel}(node.right);"), "}"],
            ["csharp"] = [$"void {pascal}(Node? node) {{", "  if (node == null) return;",
                ..Body("  Visit(node);", $"  {pascal}(node.Left);", $"  {pascal}(node.Right);"), "}"],
        };
    }

    public ValidationResult Validate(JsonElement input)
    {
        var r = TreeInput.ReadValues(input, "values", TreeInput.MaxNodes, allowEmpty: false, out var values);
        if (!r.IsValid) return r;
        if (Order(input) is null)
            return ValidationResult.Fail("Choose an order: pre-order, in-order, post-order or level-order.");
        return TreeInput.CheckShape(TreeInput.Build(values));
    }

    private static string? Order(JsonElement input) =>
        input.TryGetProperty("order", out var o) && o.ValueKind == JsonValueKind.String &&
        Orders.Contains(o.GetString()!.ToLowerInvariant().Replace("-", "").Replace(" ", ""))
            ? o.GetString()!.ToLowerInvariant().Replace("-", "").Replace(" ", "")
            : null;

    public StepSequence Generate(JsonElement input)
    {
        var r = Validate(input);
        if (!r.IsValid) throw new ArgumentException(r.Errors[0]);
        TreeInput.ReadValues(input, "values", TreeInput.MaxNodes, false, out var values);
        var order = Order(input)!;
        return new StepSequence
        {
            TopicKey = TopicKey,
            InputHash = InputHash.Of(TopicKey, input),
            Steps = BuildSteps(values, order),
            Code = CodeFor(order),
        };
    }

    public static List<Step> BuildSteps(int[] values, string order)
    {
        var tree = TreeInput.Build(values);
        var levels = order == "levelorder";
        var b = new TreeStepBuilder(tree, levels ? "Queue" : "Call stack");
        b.Counters["visited"] = 0;
        b.Counters["calls"] = 0;
        var visited = new HashSet<TreeModel.Node>();
        var nice = order switch
        {
            "preorder" => "Pre-order (node, left, right)",
            "inorder" => "In-order (left, node, right)",
            "postorder" => "Post-order (left, right, node)",
            _ => "Level-order (top to bottom, left to right)",
        };

        Dictionary<string, object?> Vars(TreeModel.Node? node) => new()
        {
            ["node"] = node?.Value,
            ["left"] = node?.Left?.Value,
            ["right"] = node?.Right?.Value,
            [levels ? "queue" : "depth"] = b.Aux.Count,
        };

        b.Add("start", 0, $"{nice} traversal of a tree with {tree.Count} nodes. Watch the {(levels ? "queue" : "call stack")} under the tree.",
            Vars(null));

        if (levels) LevelOrder();
        else Recurse(tree.Root!, []);

        b.Add("done", 0, $"Done. {nice} visits: {string.Join(", ", b.Visit)}." +
            (order == "inorder" ? " In a search tree that is sorted order." : ""), Vars(null),
            marks: visited.ToDictionary(n => n, _ => "visited"));
        return b.Steps;

        Dictionary<TreeModel.Node, string> Marks(IEnumerable<TreeModel.Node> stack, TreeModel.Node active, string kind = "active")
        {
            var marks = visited.ToDictionary(n => n, _ => "visited");
            foreach (var n in stack) marks.TryAdd(n, "onStack");
            marks[active] = kind;
            return marks;
        }

        void Recurse(TreeModel.Node node, List<TreeModel.Node> callers)
        {
            b.Aux.Add(node.Value);
            b.Counters["calls"]++;
            var name = order[..^5] + "Order";
            b.Add("call", 1, callers.Count == 0
                    ? $"Call {name}({node.Value}) on the root."
                    : $"Call {name}({node.Value}). The call stack is now {b.Aux.Count} deep.",
                Vars(node), marks: Marks(callers, node), pointers: new() { ["node"] = node }, targets: [node.Id]);

            var parts = order switch
            {
                "preorder" => new[] { 'v', 'l', 'r' },
                "inorder" => ['l', 'v', 'r'],
                _ => ['l', 'r', 'v'],
            };
            var stack = callers.Append(node).ToList();
            for (var i = 0; i < 3; i++)
            {
                var line = 3 + i;
                switch (parts[i])
                {
                    case 'v':
                        visited.Add(node);
                        b.Visit.Add(node.Value);
                        b.Counters["visited"]++;
                        b.Add("visit", line, $"Visit {node.Value}. Order so far: {string.Join(", ", b.Visit)}.",
                            Vars(node), marks: Marks(callers, node, "found"), pointers: new() { ["node"] = node }, targets: [node.Id]);
                        break;
                    case 'l':
                    case 'r':
                        var child = parts[i] == 'l' ? node.Left : node.Right;
                        var side = parts[i] == 'l' ? "left" : "right";
                        if (child is null)
                        {
                            b.Add("null", line, $"{node.Value} has no {side} child: that call returns straight away.",
                                Vars(node), marks: Marks(callers, node), pointers: new() { ["node"] = node }, predictable: true);
                        }
                        else
                        {
                            b.Add("goChild", line, $"Go {side}: {name}({child.Value}).", Vars(node),
                                marks: Marks(callers, node), pointers: new() { ["node"] = node }, predictable: true);
                            Recurse(child, stack);
                            b.Add("back", line, $"Back in {name}({node.Value}) after finishing its {side} subtree.",
                                Vars(node), marks: Marks(callers, node), pointers: new() { ["node"] = node });
                        }
                        break;
                }
            }

            b.Aux.RemoveAt(b.Aux.Count - 1);
        }

        void LevelOrder()
        {
            var q = new Queue<TreeModel.Node>();
            q.Enqueue(tree.Root!);
            b.Aux.Add(tree.Root!.Value);
            b.Add("enqueue", 1, $"Put the root ({tree.Root.Value}) in the queue.", Vars(tree.Root),
                marks: Marks(q, tree.Root, "onStack"), targets: [tree.Root.Id]);
            while (q.Count > 0)
            {
                var node = q.Dequeue();
                b.Aux.RemoveAt(0);
                visited.Add(node);
                b.Visit.Add(node.Value);
                b.Counters["visited"]++;
                b.Add("visit", 3, $"Take {node.Value} from the front of the queue and visit it. Order so far: {string.Join(", ", b.Visit)}.",
                    Vars(node), marks: Marks(q, node, "found"), pointers: new() { ["node"] = node }, targets: [node.Id]);

                foreach (var (child, side, line) in new[] { (node.Left, "left", 4), (node.Right, "right", 5) })
                {
                    if (child is null) continue;
                    q.Enqueue(child);
                    b.Aux.Add(child.Value);
                    b.Add("enqueue", line, $"Add {node.Value}'s {side} child ({child.Value}) to the back of the queue.",
                        Vars(node), marks: Marks(q, node), pointers: new() { ["node"] = node }, targets: [child.Id], predictable: true);
                }
            }
        }
    }
}
