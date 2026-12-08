using System.Text.Json;
using System.Text.RegularExpressions;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>
/// Snapshot for the graph renderer. The graph itself never changes; only the marks do.
/// </summary>
/// <param name="Nodes">Node labels, sorted.</param>
/// <param name="Edges">Pairs [from, to]; for an undirected graph the order is irrelevant.</param>
/// <param name="Directed">Draw arrowheads and follow edges one way only.</param>
/// <param name="Start">Where the search begins.</param>
/// <param name="NodeMarks">Label → <c>active</c>, <c>frontier</c> (queued / on the stack), <c>done</c>.</param>
/// <param name="EdgeMarks">"A-B" (as listed in <paramref name="Edges"/>) → <c>tree</c>, <c>checking</c>, <c>skip</c>.</param>
/// <param name="Notes">Label → small text under the node (BFS distance, DFS discovery order).</param>
/// <param name="Aux">Queue (front first) or call stack (bottom first).</param>
/// <param name="AuxLabel"><c>Queue</c> or <c>Call stack</c>.</param>
/// <param name="Visit">Labels in visiting order.</param>
public sealed record GraphState(
    IReadOnlyList<string> Nodes,
    IReadOnlyList<string[]> Edges,
    bool Directed,
    string Start,
    IReadOnlyDictionary<string, string> NodeMarks,
    IReadOnlyDictionary<string, string> EdgeMarks,
    IReadOnlyDictionary<string, string> Notes,
    IReadOnlyList<string> Aux,
    string AuxLabel,
    IReadOnlyList<string> Visit);

/// <summary>
/// Input shared by BFS and DFS: <c>{ "edges": [["A","B"],["A","C"]], "directed": false, "start": "A" }</c>.
/// Labels are single letters A–Z. Neighbours are tried in alphabetical order so every run is the same.
/// </summary>
public static partial class GraphInput
{
    public const int MaxNodes = 10;
    public const int MaxEdges = 15;

    [GeneratedRegex("^[A-Z]$")]
    private static partial Regex Label();

    public sealed record Graph(string[] Nodes, string[][] Edges, bool Directed, string Start)
    {
        public IReadOnlyList<(string To, string Key)> Neighbours(string u) =>
            Edges.SelectMany(e =>
                    e[0] == u ? [(e[1], Key(e))]
                    : !Directed && e[1] == u ? new[] { (e[0], Key(e)) }
                    : [])
                .OrderBy(x => x.Item1, StringComparer.Ordinal)
                .ToArray();

        public static string Key(string[] e) => $"{e[0]}-{e[1]}";
    }

    public static ValidationResult Validate(JsonElement input, out Graph? graph)
    {
        graph = null;
        if (input.ValueKind != JsonValueKind.Object || !input.TryGetProperty("edges", out var list) || list.ValueKind != JsonValueKind.Array)
            return ValidationResult.Fail("Enter the edges, e.g. A-B, A-C, B-D.");

        var edges = new List<string[]>();
        foreach (var e in list.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Array || e.GetArrayLength() != 2 ||
                e.EnumerateArray().Any(x => x.ValueKind != JsonValueKind.String))
            {
                return ValidationResult.Fail("Each edge joins two nodes, e.g. A-B.");
            }
            var pair = e.EnumerateArray().Select(x => x.GetString()!.Trim().ToUpperInvariant()).ToArray();
            if (!pair.All(p => Label().IsMatch(p)))
                return ValidationResult.Fail("Name nodes with single letters A to Z.");
            if (pair[0] == pair[1])
                return ValidationResult.Fail($"{pair[0]}-{pair[1]} joins a node to itself; leave self-loops out.");
            edges.Add(pair);
        }

        if (edges.Count == 0) return ValidationResult.Fail("Enter at least one edge, e.g. A-B.");
        if (edges.Count > MaxEdges) return ValidationResult.Fail($"Use at most {MaxEdges} edges so the graph stays readable.");

        var directed = input.TryGetProperty("directed", out var d) && d.ValueKind == JsonValueKind.True;
        var seen = new HashSet<string>();
        foreach (var e in edges)
        {
            var key = directed ? $"{e[0]}>{e[1]}" : string.Join("-", e.Order(StringComparer.Ordinal));
            if (!seen.Add(key)) return ValidationResult.Fail($"The edge {e[0]}-{e[1]} is listed twice.");
        }

        var nodes = edges.SelectMany(e => e).Distinct().Order(StringComparer.Ordinal).ToArray();
        if (nodes.Length > MaxNodes) return ValidationResult.Fail($"Use at most {MaxNodes} nodes.");

        if (!input.TryGetProperty("start", out var s) || s.ValueKind != JsonValueKind.String)
            return ValidationResult.Fail("Choose a start node.");
        var start = s.GetString()!.Trim().ToUpperInvariant();
        if (!nodes.Contains(start)) return ValidationResult.Fail($"The start node {start} isn't in the graph.");

        graph = new Graph(nodes, edges.ToArray(), directed, start);
        return ValidationResult.Ok;
    }

    public static Graph Read(JsonElement input)
    {
        var r = Validate(input, out var g);
        return r.IsValid ? g! : throw new ArgumentException(r.Errors[0]);
    }
}

/// <summary>Records graph steps.</summary>
internal sealed class GraphStepBuilder(GraphInput.Graph g, string auxLabel)
{
    public List<Step> Steps { get; } = [];
    public Dictionary<string, string> NodeMarks { get; } = new();
    public Dictionary<string, string> EdgeMarks { get; } = new();
    public Dictionary<string, string> Notes { get; } = new();
    public List<string> Aux { get; } = [];
    public List<string> Visit { get; } = [];
    public Dictionary<string, int> Counters { get; } = new();

    public void Add(string action, int line, string narration, Dictionary<string, object?> variables,
        string? checking = null, string? active = null, bool predictable = false)
    {
        var nodeMarks = new Dictionary<string, string>(NodeMarks);
        if (active is not null) nodeMarks[active] = "active";
        var edgeMarks = new Dictionary<string, string>(EdgeMarks);
        if (checking is not null) edgeMarks[checking] = EdgeMarks.GetValueOrDefault(checking) == "tree" ? "tree" : "checking";

        Steps.Add(new Step
        {
            Index = Steps.Count,
            Action = action,
            Targets = [],
            CodeLine = line,
            Variables = variables,
            State = new GraphState(g.Nodes, g.Edges, g.Directed, g.Start, nodeMarks, edgeMarks,
                new Dictionary<string, string>(Notes), Aux.ToArray(), auxLabel, Visit.ToArray()),
            Counters = new Dictionary<string, int>(Counters),
            Narration = narration,
            Predictable = predictable,
        });
    }
}

/// <summary>Breadth-first search (SRS §3.2.1): a queue, visiting nodes level by level.</summary>
public sealed class BfsGenerator : IStepGenerator
{
    public string TopicKey => "dsa.graphs.bfs";

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "bfs(start): visited ← {start}; q ← [start]",
                "  while q is not empty:",
                "    u ← q.dequeue(); visit(u)",
                "    for each neighbour v of u:",
                "      if v not in visited: visited.add(v); q.enqueue(v)",
                "      else: skip v (already seen)",
            ],
            ["java"] =
            [
                "void bfs(char start) { Set<Character> visited = new HashSet<>(List.of(start)); Queue<Character> q = new ArrayDeque<>(List.of(start));",
                "  while (!q.isEmpty()) {",
                "    char u = q.remove(); visit(u);",
                "    for (char v : adj.get(u)) {",
                "      if (visited.add(v)) q.add(v);",
                "      /* else: already seen */ } } }",
            ],
            ["csharp"] =
            [
                "void Bfs(char start) { var visited = new HashSet<char> { start }; var q = new Queue<char>([start]);",
                "  while (q.Count > 0) {",
                "    var u = q.Dequeue(); Visit(u);",
                "    foreach (var v in adj[u]) {",
                "      if (visited.Add(v)) q.Enqueue(v);",
                "      /* else: already seen */ } } }",
            ],
        };

    public ValidationResult Validate(JsonElement input) => GraphInput.Validate(input, out _);

    public StepSequence Generate(JsonElement input) => new()
    {
        TopicKey = TopicKey,
        InputHash = InputHash.Of(TopicKey, input),
        Steps = BuildSteps(GraphInput.Read(input)),
        Code = Code,
    };

    public static List<Step> BuildSteps(GraphInput.Graph g)
    {
        var b = new GraphStepBuilder(g, "Queue");
        var dist = new Dictionary<string, int>();
        b.Counters["visited"] = 0;
        b.Counters["edgesChecked"] = 0;

        Dictionary<string, object?> Vars(string? u = null, string? v = null) =>
            new() { ["u"] = u, ["v"] = v, ["queue"] = b.Aux.Count, ["level"] = u is null ? null : dist[u] };

        b.Add("start", 0, $"Breadth-first search from {g.Start}. Neighbours are tried in alphabetical order.", Vars());

        dist[g.Start] = 0;
        b.Notes[g.Start] = "d=0";
        b.NodeMarks[g.Start] = "frontier";
        b.Aux.Add(g.Start);
        b.Add("enqueue", 1, $"Mark {g.Start} as seen and put it in the queue. Its distance is 0.", Vars());

        while (b.Aux.Count > 0)
        {
            var u = b.Aux[0];
            b.Aux.RemoveAt(0);
            b.Visit.Add(u);
            b.Counters["visited"]++;
            b.Add("dequeue", 3, $"Take {u} from the front of the queue and visit it (distance {dist[u]}).", Vars(u), active: u);

            foreach (var (v, key) in g.Neighbours(u))
            {
                b.Counters["edgesChecked"]++;
                if (!dist.ContainsKey(v))
                {
                    dist[v] = dist[u] + 1;
                    b.Notes[v] = $"d={dist[v]}";
                    b.NodeMarks[v] = "frontier";
                    b.EdgeMarks[key] = "tree";
                    b.Aux.Add(v);
                    b.Add("discover", 5, $"{v} is new: mark it seen and add it to the back of the queue. Distance {dist[v]}.",
                        Vars(u, v), checking: key, active: u);
                }
                else
                {
                    b.Add("skip", 6, $"{v} was already seen, so skip it.", Vars(u, v), checking: key, active: u, predictable: true);
                }
            }

            b.NodeMarks[u] = "done";
        }

        var missed = g.Nodes.Where(n => !dist.ContainsKey(n)).ToArray();
        b.Add("done", 0, $"The queue is empty. Visit order: {string.Join(", ", b.Visit)}." +
            (missed.Length > 0 ? $" {string.Join(", ", missed)} can't be reached from {g.Start}." : " Each d= is the fewest edges from the start."),
            Vars());
        return b.Steps;
    }
}

/// <summary>Depth-first search (SRS §3.2.1), recursive, with the call stack shown.</summary>
public sealed class DfsGenerator : IStepGenerator
{
    public string TopicKey => "dsa.graphs.dfs";

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Code =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["pseudo"] =
            [
                "dfs(u): visited.add(u); visit(u)",
                "  for each neighbour v of u:",
                "    if v not in visited: dfs(v)",
                "    else: skip v (already visited)",
                "  return  (u is finished)",
            ],
            ["java"] =
            [
                "void dfs(char u) { visited.add(u); visit(u);",
                "  for (char v : adj.get(u)) {",
                "    if (!visited.contains(v)) dfs(v);",
                "    /* else: already visited */ }",
                "}",
            ],
            ["csharp"] =
            [
                "void Dfs(char u) { visited.Add(u); Visit(u);",
                "  foreach (var v in adj[u]) {",
                "    if (!visited.Contains(v)) Dfs(v);",
                "    /* else: already visited */ }",
                "}",
            ],
        };

    public ValidationResult Validate(JsonElement input) => GraphInput.Validate(input, out _);

    public StepSequence Generate(JsonElement input) => new()
    {
        TopicKey = TopicKey,
        InputHash = InputHash.Of(TopicKey, input),
        Steps = BuildSteps(GraphInput.Read(input)),
        Code = Code,
    };

    public static List<Step> BuildSteps(GraphInput.Graph g)
    {
        var b = new GraphStepBuilder(g, "Call stack");
        var visited = new HashSet<string>();
        b.Counters["visited"] = 0;
        b.Counters["edgesChecked"] = 0;

        Dictionary<string, object?> Vars(string? u = null, string? v = null) =>
            new() { ["u"] = u, ["v"] = v, ["depth"] = b.Aux.Count };

        b.Add("start", 0, $"Depth-first search from {g.Start}. Neighbours are tried in alphabetical order.", Vars());
        Dfs(g.Start);

        var missed = g.Nodes.Where(n => !visited.Contains(n)).ToArray();
        b.Add("done", 0, $"The call stack is empty. Visit order: {string.Join(", ", b.Visit)}." +
            (missed.Length > 0 ? $" {string.Join(", ", missed)} can't be reached from {g.Start}." : ""),
            Vars());
        return b.Steps;

        void Dfs(string u)
        {
            visited.Add(u);
            b.Aux.Add(u);
            b.Visit.Add(u);
            b.Counters["visited"]++;
            b.Notes[u] = $"#{b.Visit.Count}";
            b.NodeMarks[u] = "frontier";
            b.Add("call", 1, b.Aux.Count == 1
                    ? $"Call dfs({u}): mark it visited. It is visit #{b.Visit.Count}."
                    : $"Call dfs({u}): mark it visited (visit #{b.Visit.Count}). The call stack is {b.Aux.Count} deep.",
                Vars(u), active: u);

            foreach (var (v, key) in g.Neighbours(u))
            {
                b.Counters["edgesChecked"]++;
                if (!visited.Contains(v))
                {
                    b.EdgeMarks[key] = "tree";
                    b.Add("descend", 3, $"{v} hasn't been visited: go deeper with dfs({v}) before trying {u}'s other neighbours.",
                        Vars(u, v), checking: key, active: u, predictable: true);
                    Dfs(v);
                    b.Add("back", 2, $"Back in dfs({u}) after finishing {v}. Try {u}'s next neighbour.", Vars(u), active: u);
                }
                else
                {
                    b.Add("skip", 4, $"{v} was already visited, so skip it.", Vars(u, v), checking: key, active: u, predictable: true);
                }
            }

            b.NodeMarks[u] = "done";
            b.Aux.RemoveAt(b.Aux.Count - 1);
            b.Add("finish", 5, b.Aux.Count == 0
                    ? $"{u} has no unvisited neighbours left: dfs({u}) returns and the search is over."
                    : $"{u} has no unvisited neighbours left: dfs({u}) returns to dfs({b.Aux[^1]}).",
                Vars(u), predictable: true);
        }
    }
}
