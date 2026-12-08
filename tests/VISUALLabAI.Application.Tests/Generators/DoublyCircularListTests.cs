using System.Text.Json;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Generators;

public class DoublyCircularListTests
{
    private static JsonElement Input(string json) => JsonDocument.Parse(json).RootElement.Clone();
    private static ListVariantState L(Step s) => (ListVariantState)s.State;
    private static int[] Values(Step s) => L(s).Nodes.Select(n => n.Value).ToArray();

    private static void AssertWellFormed(List<Step> steps, int lines)
    {
        Assert.Equal("start", steps[0].Action);
        Assert.Equal("done", steps[^1].Action);
        for (var i = 0; i < steps.Count; i++)
        {
            Assert.Equal(i, steps[i].Index);
            Assert.InRange(steps[i].CodeLine, 0, lines);
            Assert.False(string.IsNullOrWhiteSpace(steps[i].Narration));
            var s = L(steps[i]);
            if (s.Nodes.Count > 0)
            {
                Assert.Equal(0, s.Pointers["head"]);
                Assert.Equal(s.Nodes.Count - 1, s.Pointers["tail"]);
            }
        }
    }

    [Fact]
    public void Doubly_operations_produce_the_right_list()
    {
        Op[] ops = [new("addFirst", 5), new("addLast", 9), new("removeLast"), new("removeFirst"), new("remove", 7), new("find", 1), new("backward")];
        var steps = DoublyCircularListGenerator.BuildSteps("doubly", [3, 7, 1], ops);
        AssertWellFormed(steps, 12);
        Assert.Equal([3, 1], Values(steps[^1]));
        Assert.Equal(["9", "5", "removed 7", "found at 1", "1 3"], L(steps[^1]).Output);
    }

    [Fact]
    public void Doubly_removeLast_needs_no_walk()
    {
        var steps = DoublyCircularListGenerator.BuildSteps("doubly", [3, 7, 1, 4], [new("removeLast")]);
        Assert.DoesNotContain(steps, s => s.Action == "walk");
        Assert.Equal(0, steps[^1].Counters["hops"]);
        Assert.Equal(4, L(steps.Single(s => s.Action == "unlink")).Removed!.Value);
    }

    [Fact]
    public void Circular_removeLast_walks_round_to_the_node_before_tail()
    {
        var steps = DoublyCircularListGenerator.BuildSteps("circular", [3, 7, 1, 4], [new("removeLast")]);
        AssertWellFormed(steps, 11);
        Assert.Equal(3, steps.Count(s => s.Action == "walk"));       // cur = 3, 7, 1
        Assert.Equal([3, 7, 1], Values(steps[^1]));
        Assert.Equal(2, steps[^1].Counters["hops"]);
    }

    [Fact]
    public void Circular_find_stops_when_it_is_back_at_head()
    {
        var steps = DoublyCircularListGenerator.BuildSteps("circular", [3, 7], [new("find", 9), new("traverse")]);
        var notFound = steps.Single(s => s.Action == "notFound");
        Assert.Contains("all the way round", notFound.Narration);
        Assert.Equal(["not found", "3 7"], L(steps[^1]).Output);
    }

    [Theory]
    [InlineData("doubly")]
    [InlineData("circular")]
    public void Adding_to_an_empty_list_and_emptying_it(string kind)
    {
        var steps = DoublyCircularListGenerator.BuildSteps(kind, [], [new("addLast", 8), new("removeFirst"), new("removeLast")]);
        Assert.Empty(Values(steps[^1]));
        Assert.Equal(["8", "empty"], L(steps[^1]).Output);
        Assert.Empty(L(steps[^1]).Pointers);
    }

    [Fact]
    public void Removing_middle_head_and_tail_in_a_circular_list()
    {
        var steps = DoublyCircularListGenerator.BuildSteps("circular", [3, 7, 1, 4], [new("remove", 7), new("remove", 3), new("remove", 4)]);
        Assert.Equal([1], Values(steps[^1]));
        Assert.Contains(steps, s => s.Narration.Contains("It was the head"));
        Assert.Contains(steps, s => s.Narration.Contains("It was the tail"));
    }

    [Theory]
    [InlineData("""{"kind":"doubly","initial":[3,7],"ops":[{"op":"backward"}]}""", null)]
    [InlineData("""{"kind":"circular","initial":[],"ops":[{"op":"addFirst","value":4},{"op":"traverse"}]}""", null)]
    [InlineData("""{"kind":"circular","initial":[3],"ops":[{"op":"backward"}]}""", "isn’t an operation")]
    [InlineData("""{"kind":"doubly","initial":[3],"ops":[{"op":"traverse"}]}""", "isn’t an operation")]
    [InlineData("""{"kind":"sideways","initial":[3],"ops":[{"op":"find","value":3}]}""", "Choose a kind")]
    [InlineData("""{"kind":"doubly","ops":[{"op":"find","value":3}]}""", "Start with")]
    public void Input_is_validated(string json, string? error)
    {
        var r = new DoublyCircularListGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid, string.Join("; ", r.Errors));
        else Assert.Contains(error, r.Errors[0]);
    }
}
