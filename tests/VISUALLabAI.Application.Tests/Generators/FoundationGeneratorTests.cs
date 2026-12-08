using System.Text.Json;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Generators;

public class FoundationGeneratorTests
{
    private static JsonElement Input(string json) => JsonDocument.Parse(json).RootElement.Clone();
    private static ArrayMemoryState M(Step s) => (ArrayMemoryState)s.State;
    private static RecursionState R(Step s) => (RecursionState)s.State;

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

    // ---------- Arrays & memory ----------

    [Fact]
    public void Get_and_set_compute_the_address_directly()
    {
        var steps = ArrayMemoryGenerator.BuildSteps(6, [12, 5, 8], [new("get", Index: 2), new("set", 9, 0)]);
        AssertWellFormed(steps, 9);
        Assert.Equal("1000 + 2 × 4 = 1008", M(steps.First(s => s.Action == "address")).Formula);
        Assert.Equal(["8"], M(steps.First(s => s.Action == "read")).Output);
        Assert.Equal([9, 5, 8, null, null, null], M(steps[^1]).Cells);
        Assert.Equal(0, steps[^1].Counters["moves"]);
    }

    [Fact]
    public void Insert_shifts_right_and_removeAt_shifts_left()
    {
        var steps = ArrayMemoryGenerator.BuildSteps(6, [12, 5, 8, 3], [new("insert", 7, 1), new("removeAt", Index: 0)]);
        Assert.Equal(3, steps.Count(s => s.Action == "shift" && s.CodeLine == 5));   // 3, 8, 5 move right
        Assert.Equal(4, steps.Count(s => s.Action == "shift" && s.CodeLine == 8));   // 7, 5, 8, 3 move left
        var last = M(steps[^1]);
        Assert.Equal([7, 5, 8, 3, null, null], last.Cells);
        Assert.Equal(4, last.Length);
        Assert.Equal(["inserted 7", "12"], last.Output);
        Assert.Equal(7, steps[^1].Counters["moves"]);
    }

    [Fact]
    public void Bounds_and_capacity_are_enforced()
    {
        var steps = ArrayMemoryGenerator.BuildSteps(3, [1, 2, 3], [new("get", Index: 3), new("insert", 4, 0), new("removeAt", Index: 5)]);
        Assert.Equal(["out of bounds", "full", "out of bounds"], M(steps[^1]).Output);
        Assert.Equal([1, 2, 3], M(steps[^1]).Cells);
    }

    [Theory]
    [InlineData("""{"capacity":6,"initial":[1,2],"ops":[{"op":"get","index":1}]}""", null)]
    [InlineData("""{"capacity":6,"initial":[1,2],"ops":[{"op":"get"}]}""", "needs a position, e.g. get 1")]
    [InlineData("""{"capacity":2,"initial":[1,2,3],"ops":[{"op":"get","index":1}]}""", "don't fit")]
    [InlineData("""{"capacity":11,"initial":[],"ops":[{"op":"get","index":1}]}""", "Capacity")]
    public void Array_input_is_validated(string json, string? error)
    {
        var r = new ArrayMemoryGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid, string.Join("; ", r.Errors));
        else Assert.Contains(error, r.Errors[0]);
    }

    // ---------- Recursion ----------

    [Fact]
    public void Factorial_builds_a_chain_of_frames_then_unwinds()
    {
        var steps = RecursionGenerator.BuildSteps("factorial", 4);
        AssertWellFormed(steps, 3);
        Assert.Equal(4, steps.Max(s => R(s).Stack.Count));
        var deepest = steps.First(s => R(s).Stack.Count == 4);
        Assert.Equal(["factorial(4)", "factorial(3)", "factorial(2)", "factorial(1)"], R(deepest).Stack.Select(f => f.Call));
        Assert.Equal("active", R(deepest).Stack[^1].Status);
        Assert.Equal("waiting", R(deepest).Stack[0].Status);
        Assert.Equal(["factorial(4) = 24"], R(steps[^1]).Output);
        Assert.Empty(R(steps[^1]).Stack);
        Assert.Equal("24", R(steps[^1]).Calls[0].Result);
    }

    [Fact]
    public void Fibonacci_makes_a_call_tree_with_repeats()
    {
        var steps = RecursionGenerator.BuildSteps("fibonacci", 5);
        AssertWellFormed(steps, 5);
        var calls = R(steps[^1]).Calls;
        Assert.Equal(15, calls.Count);                           // fib(5) makes 15 calls
        Assert.Equal("5", calls[0].Result);
        Assert.Equal(3, calls.Count(c => c.Call == "fib(2)"));
        Assert.Contains("computed", steps[^1].Narration);
        Assert.All(calls, c => Assert.Equal("done", c.Status));
        Assert.Contains(steps, s => s.Action == "base" && R(s).Stack[^1].Call is "fib(1)" or "fib(0)");
    }

    [Fact]
    public void Hanoi_moves_every_disc_legally()
    {
        var steps = RecursionGenerator.BuildSteps("hanoi", 3);
        AssertWellFormed(steps, 5);
        foreach (var s in steps)
            foreach (var peg in R(s).Pegs!)
                Assert.Equal(peg.OrderDescending(), peg);           // bigger discs always below smaller ones
        var last = R(steps[^1]);
        Assert.Equal([[], [], [3, 2, 1]], last.Pegs!.Select(p => p.ToArray()).ToArray());
        Assert.Equal(7, last.Output.Count);
        Assert.Equal("1: A→C", last.Output[0]);
    }

    [Theory]
    [InlineData("""{"function":"factorial","n":5}""", null)]
    [InlineData("""{"function":"Fibonacci","n":0}""", null)]
    [InlineData("""{"function":"fibonacci","n":7}""", "roughly doubles")]
    [InlineData("""{"function":"hanoi","n":0}""", "from 1 to 4 discs")]
    [InlineData("""{"function":"ackermann","n":2}""", "Choose a function")]
    [InlineData("""{"function":"factorial"}""", "whole number")]
    public void Recursion_input_is_validated(string json, string? error)
    {
        var r = new RecursionGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid, string.Join("; ", r.Errors));
        else Assert.Contains(error, r.Errors[0]);
    }
}

public class HeapSortTests
{
    private static ArrayState A(Step s) => (ArrayState)s.State;

    [Theory]
    [InlineData(new[] { 4, 10, 3, 5, 1 })]
    [InlineData(new[] { 9, 8, 7, 6, 5, 4, 3, 2, 1, 1 })]
    [InlineData(new[] { 2, 1 })]
    public void Heap_sort_sorts(int[] input)
    {
        var steps = HeapSortGenerator.BuildSteps(input);
        Assert.Equal(input.Order(), A(steps[^1]).Array);
        Assert.Equal(input.Length, A(steps[^1]).Sorted.Length);
        Assert.Equal("start", steps[0].Action);
        Assert.All(steps, s => Assert.InRange(s.CodeLine, 0, 8));
    }

    [Fact]
    public void After_building_the_heap_every_parent_is_at_least_its_children()
    {
        var steps = HeapSortGenerator.BuildSteps([3, 9, 2, 1, 4, 5]);
        var heap = A(steps.Single(s => s.Action == "heapBuilt")).Array;
        for (var i = 0; i < heap.Length; i++)
        {
            if (2 * i + 1 < heap.Length) Assert.True(heap[i] >= heap[2 * i + 1]);
            if (2 * i + 2 < heap.Length) Assert.True(heap[i] >= heap[2 * i + 2]);
        }
        Assert.Equal(9, heap[0]);
    }

    [Fact]
    public void Heap_size_shrinks_as_values_are_placed()
    {
        var steps = HeapSortGenerator.BuildSteps([5, 2, 8, 1]);
        var sizes = steps.Where(s => s.Action == "swap" && s.CodeLine == 3).Select(s => (int)s.Variables["heapSize"]!).ToArray();
        Assert.Equal([3, 2, 1], sizes);
    }
}
