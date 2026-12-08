using System.Text.Json;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Generators;

public class LinearStructureTests
{
    private static JsonElement Input(string json) => JsonDocument.Parse(json).RootElement.Clone();
    private static CellsState Cells(Step s) => (CellsState)s.State;
    private static LinkedListState List(Step s) => (LinkedListState)s.State;
    private static int[] Values(LinkedListState s) => s.Nodes.Select(n => n.Value).ToArray();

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

    // ---------- Stack ----------

    [Fact]
    public void Stack_is_last_in_first_out()
    {
        Op[] ops = [new("push", 4), new("push", 7), new("push", 1), new("pop"), new("peek"), new("pop")];
        var steps = StackGenerator.BuildSteps(5, ops);
        AssertWellFormed(steps, 6);
        var last = Cells(steps[^1]);
        Assert.Equal(["1", "7", "7"], last.Output);
        Assert.Equal([4, null, null, null, null], last.Cells);
        Assert.Equal(0, last.Pointers["top"]);
        Assert.Equal(1, steps[^1].Counters["size"]);
    }

    [Fact]
    public void Stack_shows_overflow_and_underflow()
    {
        var steps = StackGenerator.BuildSteps(2, [new("pop"), new("push", 1), new("push", 2), new("push", 3), new("peek")]);
        Assert.Contains(steps, s => s.Action == "underflow");
        var overflow = steps.Single(s => s.Action == "overflow");
        Assert.Equal("error", Cells(overflow).Marks["1"]);
        Assert.Equal(3, Cells(overflow).Incoming);
        Assert.Equal(["underflow", "overflow", "2"], Cells(steps[^1]).Output);
    }

    [Fact]
    public void Empty_stack_has_no_top_pointer()
    {
        var steps = StackGenerator.BuildSteps(3, [new("push", 5), new("pop")]);
        Assert.Empty(Cells(steps[^1]).Pointers);
        Assert.Equal(5, Cells(steps.Single(s => s.Action == "pop")).Outgoing);
    }

    // ---------- Queue ----------

    [Fact]
    public void Queue_is_first_in_first_out()
    {
        Op[] ops = [new("enqueue", 4), new("enqueue", 7), new("enqueue", 1), new("dequeue"), new("peek")];
        var steps = QueueGenerator.BuildSteps(4, ops);
        AssertWellFormed(steps, 6);
        var last = Cells(steps[^1]);
        Assert.Equal(["4", "7"], last.Output);
        Assert.Equal(1, last.Pointers["front"]);
        Assert.Equal(3, last.Pointers["rear"]);
    }

    [Fact]
    public void Queue_wraps_around()
    {
        Op[] ops = [new("enqueue", 1), new("enqueue", 2), new("enqueue", 3), new("dequeue"), new("dequeue"), new("enqueue", 4), new("enqueue", 5)];
        var steps = QueueGenerator.BuildSteps(3, ops);
        var last = Cells(steps[^1]);
        // 4 and 5 reuse slots 0 and 1 after 1 and 2 left; 3 is still at the front.
        Assert.Equal([4, 5, 3], last.Cells);
        Assert.Equal(["1", "2"], last.Output);
        Assert.Equal(2, last.Pointers["front"]);
        Assert.Equal(2, last.Pointers["rear"]);
        Assert.Contains(steps, s => s.Narration.Contains("wraps around"));
    }

    [Fact]
    public void Full_queue_overflows_and_empty_queue_underflows()
    {
        var steps = QueueGenerator.BuildSteps(2, [new("dequeue"), new("enqueue", 1), new("enqueue", 2), new("enqueue", 3)]);
        Assert.Equal(["underflow", "overflow"], Cells(steps[^1]).Output);
    }

    [Theory]
    [InlineData("""{"capacity":5,"ops":[{"op":"push","value":5},{"op":"pop"}]}""", null)]
    [InlineData("""{"capacity":5,"ops":[]}""", "at least one operation")]
    [InlineData("""{"capacity":5,"ops":[{"op":"jump"}]}""", "isn’t an operation")]
    [InlineData("""{"capacity":5,"ops":[{"op":"push"}]}""", "needs a whole number")]
    [InlineData("""{"capacity":5,"ops":[{"op":"push","value":500}]}""", "from 1 to 99")]
    [InlineData("""{"capacity":9,"ops":[{"op":"pop"}]}""", "Capacity must be from 2 to 8")]
    [InlineData("""{"ops":[{"op":"pop"}]}""", "Capacity")]
    public void Stack_input_is_validated(string json, string? error)
    {
        var r = new StackGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid, string.Join("; ", r.Errors));
        else Assert.Contains(error, r.Errors[0]);
    }

    [Fact]
    public void Op_names_are_matched_case_insensitively()
    {
        var r = new QueueGenerator().Validate(Input("""{"capacity":3,"ops":[{"op":"ENQUEUE","value":2}]}"""));
        Assert.True(r.IsValid);
    }

    // ---------- Linked list ----------

    [Fact]
    public void Linked_list_operations_produce_the_right_list()
    {
        Op[] ops = [new("addFirst", 5), new("addLast", 9), new("insert", 4, 2), new("remove", 7), new("find", 9)];
        var steps = LinkedListGenerator.BuildSteps([3, 7, 1], ops);
        AssertWellFormed(steps, 13);
        var last = List(steps[^1]);
        Assert.Equal([5, 3, 4, 1, 9], Values(last));
        Assert.Equal(["removed 7", "found at 4"], last.Output);
    }

    [Fact]
    public void New_node_is_drawn_detached_before_it_is_linked()
    {
        var steps = LinkedListGenerator.BuildSteps([3, 7], [new("insert", 5, 1)]);
        var linkNext = steps.Single(s => s.Action == "linkNext");
        var state = List(linkNext);
        Assert.Equal(5, state.Detached!.Value);
        Assert.Equal(1, state.DetachedAt);
        Assert.Equal(1, state.DetachedNext);   // points at 7
        Assert.Equal([3, 7], Values(state));    // not linked yet
        Assert.Equal([3, 5, 7], Values(List(steps.Single(s => s.Action == "link"))));
    }

    [Fact]
    public void Node_ids_stay_stable_across_steps()
    {
        var steps = LinkedListGenerator.BuildSteps([3, 7], [new("addFirst", 1)]);
        var before = List(steps[0]).Nodes.Select(n => n.Id).ToArray();
        var after = List(steps[^1]).Nodes.Skip(1).Select(n => n.Id).ToArray();
        Assert.Equal(before, after);
    }

    [Fact]
    public void Removing_the_head_and_a_missing_value()
    {
        var steps = LinkedListGenerator.BuildSteps([3, 7], [new("remove", 3), new("remove", 42)]);
        Assert.Equal([7], Values(List(steps[^1])));
        Assert.Equal(["removed 3", "not found"], List(steps[^1]).Output);
        Assert.Equal(3, List(steps.First(s => s.Action == "unlink")).Removed!.Value);
    }

    [Fact]
    public void Insert_past_the_end_is_an_error_and_changes_nothing()
    {
        var steps = LinkedListGenerator.BuildSteps([3], [new("insert", 5, 4)]);
        Assert.Contains(steps, s => s.Action == "error");
        Assert.Equal([3], Values(List(steps[^1])));
    }

    [Fact]
    public void Add_to_an_empty_list_sets_head()
    {
        var steps = LinkedListGenerator.BuildSteps([], [new("addLast", 8), new("find", 2)]);
        Assert.Equal([8], Values(List(steps[^1])));
        Assert.Equal(["not found"], List(steps[^1]).Output);
    }

    [Theory]
    [InlineData("""{"initial":[3,7],"ops":[{"op":"insert","value":5,"index":1}]}""", null)]
    [InlineData("""{"initial":[],"ops":[{"op":"addFirst","value":5}]}""", null)]
    [InlineData("""{"ops":[{"op":"addFirst","value":5}]}""", "Start with")]
    [InlineData("""{"initial":[1,2,3,4,5,6,7],"ops":[{"op":"find","value":5}]}""", "at most 6")]
    [InlineData("""{"initial":[3],"ops":[{"op":"insert","value":5}]}""", "needs a position")]
    [InlineData("""{"initial":[1,2,3,4,5,6],"ops":[{"op":"addLast","value":1},{"op":"addLast","value":1},{"op":"addLast","value":1},{"op":"addLast","value":1},{"op":"addLast","value":1}]}""", "10 nodes")]
    public void Linked_list_input_is_validated(string json, string? error)
    {
        var r = new LinkedListGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid, string.Join("; ", r.Errors));
        else Assert.Contains(error, r.Errors[0]);
    }
}
