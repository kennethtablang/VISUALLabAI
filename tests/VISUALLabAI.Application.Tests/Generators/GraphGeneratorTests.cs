using System.Text.Json;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Generators;

public class GraphGeneratorTests
{
    private static JsonElement Input(string json) => JsonDocument.Parse(json).RootElement.Clone();
    private static GraphState G(Step s) => (GraphState)s.State;

    // A─B─D, A─C─E, B─C, D─F (undirected). Alphabetical neighbours.
    private const string Sample = """{"edges":[["A","B"],["A","C"],["B","D"],["C","E"],["B","C"],["D","F"]],"start":"A"}""";

    private static GraphInput.Graph Graph(string json) => GraphInput.Read(Input(json));

    private static void AssertWellFormed(List<Step> steps, int lines)
    {
        Assert.Equal("start", steps[0].Action);
        Assert.Equal("done", steps[^1].Action);
        for (var i = 0; i < steps.Count; i++)
        {
            Assert.Equal(i, steps[i].Index);
            Assert.InRange(steps[i].CodeLine, 0, lines);
            Assert.False(string.IsNullOrWhiteSpace(steps[i].Narration));
        }
    }

    [Fact]
    public void Bfs_visits_level_by_level_and_records_distances()
    {
        var steps = BfsGenerator.BuildSteps(Graph(Sample));
        AssertWellFormed(steps, 6);
        var last = G(steps[^1]);
        Assert.Equal(["A", "B", "C", "D", "E", "F"], last.Visit);
        Assert.Equal("d=2", last.Notes["D"]);
        Assert.Equal("d=3", last.Notes["F"]);
        Assert.Empty(last.Aux);
        Assert.All(last.Nodes, n => Assert.Equal("done", last.NodeMarks[n]));
        // 5 tree edges for 6 nodes; B-C is the one non-tree edge.
        Assert.Equal(5, last.EdgeMarks.Count(kv => kv.Value == "tree"));
        Assert.False(last.EdgeMarks.ContainsKey("B-C"));
        Assert.Equal(12, steps[^1].Counters["edgesChecked"]);   // each undirected edge seen from both ends
    }

    [Fact]
    public void Bfs_queue_holds_the_frontier()
    {
        var steps = BfsGenerator.BuildSteps(Graph(Sample));
        var afterA = steps.Last(s => G(s).Visit.Count == 1);
        Assert.Equal(["B", "C"], G(afterA).Aux);
        Assert.Equal("frontier", G(afterA).NodeMarks["B"]);
        Assert.Contains(steps, s => s.Action == "skip" && s.Narration.StartsWith("C was already seen"));
    }

    [Fact]
    public void Dfs_goes_deep_first_and_unwinds_the_call_stack()
    {
        var steps = DfsGenerator.BuildSteps(Graph(Sample));
        AssertWellFormed(steps, 5);
        var last = G(steps[^1]);
        // A → B → C → E (back) → D → F
        Assert.Equal(["A", "B", "C", "E", "D", "F"], last.Visit);
        Assert.Empty(last.Aux);
        var deepest = steps.Max(s => G(s).Aux.Count);
        Assert.Equal(4, deepest);                                   // A, B, C, E
        Assert.Equal("#4", last.Notes["E"]);
        Assert.Equal(5, last.EdgeMarks.Count(kv => kv.Value == "tree"));
    }

    [Fact]
    public void Directed_edges_are_followed_one_way_and_unreachable_nodes_are_reported()
    {
        var g = Graph("""{"edges":[["A","B"],["C","A"],["B","D"]],"directed":true,"start":"A"}""");
        var bfs = BfsGenerator.BuildSteps(g);
        Assert.Equal(["A", "B", "D"], G(bfs[^1]).Visit);
        Assert.Contains("C can't be reached", bfs[^1].Narration);
        Assert.Equal(["A", "B", "D"], G(DfsGenerator.BuildSteps(g)[^1]).Visit);
    }

    [Theory]
    [InlineData(Sample, null)]
    [InlineData("""{"edges":[["a","b"]],"start":"a"}""", null)]
    [InlineData("""{"edges":[],"start":"A"}""", "at least one edge")]
    [InlineData("""{"edges":[["A","A"]],"start":"A"}""", "itself")]
    [InlineData("""{"edges":[["A","BB"]],"start":"A"}""", "single letters")]
    [InlineData("""{"edges":[["A","B"],["B","A"]],"start":"A"}""", "listed twice")]
    [InlineData("""{"edges":[["A","B"]],"start":"Z"}""", "isn't in the graph")]
    [InlineData("""{"edges":[["A","B"]]}""", "start node")]
    public void Graph_input_is_validated(string json, string? error)
    {
        var r = new BfsGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid, string.Join("; ", r.Errors));
        else Assert.Contains(error, r.Errors[0]);
    }

    [Fact]
    public void Opposite_directed_edges_are_allowed()
    {
        var r = new DfsGenerator().Validate(Input("""{"edges":[["A","B"],["B","A"]],"directed":true,"start":"A"}"""));
        Assert.True(r.IsValid);
    }
}
