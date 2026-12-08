using System.Text.Json;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Generators;

public class TreeGeneratorTests
{
    private static JsonElement Input(string json) => JsonDocument.Parse(json).RootElement.Clone();
    private static TreeState Tree(Step s) => (TreeState)s.State;

    /// <summary>In-order values of a snapshot (sorted for a valid BST).</summary>
    private static List<int> InOrder(TreeState t)
    {
        var byId = t.Nodes.ToDictionary(n => n.Id);
        var result = new List<int>();
        void Walk(int? id)
        {
            if (id is null) return;
            var n = byId[id.Value];
            Walk(n.Left);
            result.Add(n.Value);
            Walk(n.Right);
        }
        Walk(t.Root);
        return result;
    }

    private static int ValueAt(TreeState t, int id) => t.Nodes.Single(n => n.Id == id).Value;

    private static void AssertWellFormed(List<Step> steps, int lines)
    {
        Assert.Equal("start", steps[0].Action);
        Assert.Equal("done", steps[^1].Action);
        for (var i = 0; i < steps.Count; i++)
        {
            Assert.Equal(i, steps[i].Index);
            Assert.InRange(steps[i].CodeLine, 0, lines);
            Assert.False(string.IsNullOrWhiteSpace(steps[i].Narration));
            var t = Tree(steps[i]);
            Assert.Equal(InOrder(t).Order(), InOrder(t));          // BST order always holds
            Assert.Equal(t.Nodes.Count, InOrder(t).Count);           // every node reachable from root
        }
    }

    // ---------- BST ----------

    [Fact]
    public void Insert_search_and_delete_keep_the_tree_ordered()
    {
        Op[] ops = [new("insert", 60), new("search", 40), new("delete", 30), new("delete", 50), new("search", 99)];
        var steps = BstGenerator.BuildSteps([50, 30, 70, 20, 40, 80], ops);
        AssertWellFormed(steps, 13);
        var last = Tree(steps[^1]);
        Assert.Equal([20, 40, 60, 70, 80], InOrder(last));
        Assert.Equal(["inserted 60", "found 40", "deleted 30", "deleted 50", "not found"], last.Output);
    }

    [Fact]
    public void Insert_walks_down_comparing_and_adds_a_leaf()
    {
        var steps = BstGenerator.BuildSteps([50, 30, 70], [new("insert", 35)]);
        var moves = steps.Where(s => s.Action == "move").ToList();
        Assert.Single(moves);                                       // 35 < 50 → go to 30
        Assert.Equal(30, ValueAt(Tree(moves[0]), Tree(moves[0]).Pointers["cur"]));
        Assert.Equal(35, Tree(moves[0]).Pending);
        var insert = steps.Single(s => s.Action == "insert");
        Assert.Equal("new", Tree(insert).Marks[insert.Targets[0].ToString()]);
        Assert.Contains("right child", insert.Narration);
        Assert.Equal(2, steps[^1].Counters["comparisons"]);
    }

    [Fact]
    public void Duplicates_are_not_inserted()
    {
        var steps = BstGenerator.BuildSteps([50, 30], [new("insert", 30)]);
        Assert.Contains(steps, s => s.Action == "duplicate");
        Assert.Equal(2, Tree(steps[^1]).Nodes.Count);
    }

    [Fact]
    public void Deleting_a_node_with_two_children_uses_the_successor()
    {
        // 50's successor is 60 (leftmost of the right subtree 70 → 60).
        var steps = BstGenerator.BuildSteps([50, 30, 70, 60, 80, 65], [new("delete", 50)]);
        var copy = steps.Single(s => s.Action == "copy");
        Assert.Equal(60, ValueAt(Tree(copy), Tree(copy).Root!.Value));
        Assert.Contains(steps, s => s.Action == "succ" && s.Narration.StartsWith("60 has no left child"));
        var last = Tree(steps[^1]);
        Assert.Equal([30, 60, 65, 70, 80], InOrder(last));
        Assert.Equal(60, ValueAt(last, last.Root!.Value));
    }

    [Fact]
    public void Deleting_a_leaf_one_child_and_the_last_node()
    {
        var steps = BstGenerator.BuildSteps([50, 30, 20], [new("delete", 20), new("delete", 50), new("delete", 30)]);
        Assert.Contains(steps, s => s.Narration.Contains("It is a leaf"));
        Assert.Contains(steps, s => s.Narration.Contains("is the new root"));
        Assert.Contains(steps, s => s.Narration.Contains("the tree is now empty"));
        Assert.Null(Tree(steps[^1]).Root);
    }

    [Fact]
    public void Insert_into_an_empty_tree_makes_a_root()
    {
        var steps = BstGenerator.BuildSteps([], [new("insert", 9), new("search", 9)]);
        Assert.Equal("insertRoot", steps[1].Action);
        Assert.Equal(["found 9"], Tree(steps[^1]).Output);
    }

    [Theory]
    [InlineData("""{"initial":[50,30,70],"ops":[{"op":"insert","value":60}]}""", null)]
    [InlineData("""{"initial":[],"ops":[{"op":"insert","value":60}]}""", null)]
    [InlineData("""{"initial":[50,50],"ops":[{"op":"search","value":50}]}""", "only once")]
    [InlineData("""{"initial":[1,2,3,4,5,6,7],"ops":[{"op":"search","value":5}]}""", "levels tall")]
    [InlineData("""{"initial":[1,2,3,4,5],"ops":[{"op":"insert","value":6},{"op":"insert","value":7}]}""", "levels tall")]
    [InlineData("""{"initial":[50],"ops":[{"op":"remove","value":50}]}""", "isn’t an operation")]
    public void Bst_input_is_validated(string json, string? error)
    {
        var r = new BstGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid, string.Join("; ", r.Errors));
        else Assert.Contains(error, r.Errors[0]);
    }

    // ---------- Traversals ----------

    private static readonly int[] Sample = [50, 30, 70, 20, 40, 60, 80];

    [Theory]
    [InlineData("preorder", new[] { 50, 30, 20, 40, 70, 60, 80 })]
    [InlineData("inorder", new[] { 20, 30, 40, 50, 60, 70, 80 })]
    [InlineData("postorder", new[] { 20, 40, 30, 60, 80, 70, 50 })]
    [InlineData("levelorder", new[] { 50, 30, 70, 20, 40, 60, 80 })]
    public void Traversals_visit_in_the_right_order(string order, int[] expected)
    {
        var steps = TraversalGenerator.BuildSteps(Sample, order);
        AssertWellFormed(steps, 5);
        Assert.Equal(expected, Tree(steps[^1]).Visit);
        Assert.Equal(expected, steps.Where(s => s.Action == "visit").Select(s => ValueAt(Tree(s), s.Targets[0])));
        Assert.Empty(Tree(steps[^1]).Aux);   // stack unwound / queue drained
    }

    [Fact]
    public void Recursive_traversal_shows_the_call_stack()
    {
        var steps = TraversalGenerator.BuildSteps(Sample, "inorder");
        Assert.Equal("Call stack", Tree(steps[0]).AuxLabel);
        // Visiting 20 happens three calls deep: 50 → 30 → 20.
        var visit20 = steps.First(s => s.Action == "visit");
        Assert.Equal([50, 30, 20], Tree(visit20).Aux);
        Assert.Equal(7, steps[^1].Counters["calls"]);
        Assert.Equal(8, steps.Count(s => s.Action == "null"));   // 4 leaves × 2 empty children
    }

    [Fact]
    public void Level_order_uses_a_queue()
    {
        var steps = TraversalGenerator.BuildSteps(Sample, "levelorder");
        Assert.Equal("Queue", Tree(steps[0]).AuxLabel);
        var visit50 = steps.First(s => s.Action == "visit");
        Assert.Empty(Tree(visit50).Aux);                                         // root dequeued
        // Its two children are then added to the back of the queue.
        Assert.Equal([30, 70], Tree(steps[visit50.Index + 2]).Aux);
        Assert.Equal("enqueue", steps[visit50.Index + 2].Action);
    }

    [Theory]
    [InlineData("""{"values":[50,30,70],"order":"in-order"}""", null)]
    [InlineData("""{"values":[50,30,70],"order":"Level Order"}""", null)]
    [InlineData("""{"values":[50,30,70],"order":"sideways"}""", "Choose an order")]
    [InlineData("""{"values":[],"order":"inorder"}""", "at least one")]
    public void Traversal_input_is_validated(string json, string? error)
    {
        var r = new TraversalGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid, string.Join("; ", r.Errors));
        else Assert.Contains(error, r.Errors[0]);
    }

    [Fact]
    public void Traversal_code_matches_the_order()
    {
        var seq = new TraversalGenerator().Generate(Input("""{"values":[2,1,3],"order":"postorder"}"""));
        Assert.Equal("  visit(node)", seq.Code["pseudo"][4]);   // line 5 in post-order
        Assert.Equal("  postOrder(node.left)", seq.Code["pseudo"][2]);
    }
}
