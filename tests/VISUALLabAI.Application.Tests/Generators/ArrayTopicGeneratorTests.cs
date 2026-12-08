using System.Text.Json;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Generators;

/// <summary>Selection/Insertion Sort and Linear/Binary Search generators.</summary>
public class ArrayTopicGeneratorTests
{
    private static JsonElement Input(string json) => JsonDocument.Parse(json).RootElement.Clone();
    private static ArrayState StateOf(Step s) => (ArrayState)s.State;

    public static TheoryData<int[]> Arrays => new()
    {
        { [5, 2, 8, 1, 9, 3] },
        { [1, 2, 3, 4] },
        { [9, 8, 7, 6, 5, 4, 3, 2, 1, 1] },
        { [4, 4, 4] },
        { [2, 1] },
    };

    private static void AssertWellFormed(List<Step> steps, int codeLines)
    {
        Assert.Equal("start", steps[0].Action);
        for (var i = 0; i < steps.Count; i++)
        {
            Assert.Equal(i, steps[i].Index);
            Assert.InRange(steps[i].CodeLine, 0, codeLines);
            Assert.False(string.IsNullOrWhiteSpace(steps[i].Narration));
        }
    }

    // ---------- Selection Sort ----------

    [Theory, MemberData(nameof(Arrays))]
    public void Selection_sort_sorts_and_ends_all_sorted(int[] input)
    {
        var steps = SelectionSortGenerator.BuildSteps(input);
        AssertWellFormed(steps, 7);
        var last = StateOf(steps[^1]);
        Assert.Equal(input.Order().ToArray(), last.Array);
        Assert.Equal(Enumerable.Range(0, input.Length), last.Sorted);
        Assert.Equal("done", steps[^1].Action);
    }

    [Fact]
    public void Selection_sort_counts_n_squared_comparisons_and_at_most_n_minus_1_swaps()
    {
        var steps = SelectionSortGenerator.BuildSteps([5, 2, 8, 1, 9, 3]);
        Assert.Equal(15, steps[^1].Counters["comparisons"]);   // 5+4+3+2+1
        Assert.True(steps[^1].Counters["swaps"] <= 5);
        Assert.Equal(steps.Count(s => s.Action == "swap"), steps[^1].Counters["swaps"]);
    }

    [Fact]
    public void Selection_sort_marks_the_current_minimum()
    {
        var steps = SelectionSortGenerator.BuildSteps([5, 2, 8, 1]);
        var newMin = steps.First(s => s.Action == "newMin");
        var state = StateOf(newMin);
        Assert.Equal("min", state.Marks[newMin.Targets[0].ToString()]);
        Assert.Equal(newMin.Targets[0], state.Pointers["min"]);
        Assert.Equal(2, state.Array[newMin.Targets[0]]);
    }

    [Fact]
    public void Selection_sort_already_in_place_does_not_swap()
    {
        var steps = SelectionSortGenerator.BuildSteps([1, 2, 3]);
        Assert.DoesNotContain(steps, s => s.Action == "swap");
        Assert.Equal(2, steps.Count(s => s.Action == "noSwap"));
    }

    // ---------- Insertion Sort ----------

    [Theory, MemberData(nameof(Arrays))]
    public void Insertion_sort_sorts_and_ends_all_sorted(int[] input)
    {
        var steps = InsertionSortGenerator.BuildSteps(input);
        AssertWellFormed(steps, 7);
        var last = StateOf(steps[^1]);
        Assert.Equal(input.Order().ToArray(), last.Array);
        Assert.Equal(Enumerable.Range(0, input.Length), last.Sorted);
    }

    [Fact]
    public void Insertion_sort_on_sorted_input_makes_no_shifts()
    {
        var steps = InsertionSortGenerator.BuildSteps([1, 2, 3, 4]);
        Assert.Equal(0, steps[^1].Counters["shifts"]);
        Assert.Equal(3, steps[^1].Counters["comparisons"]);
    }

    [Fact]
    public void Insertion_sort_keeps_the_key_aside_and_marks_its_hole()
    {
        var steps = InsertionSortGenerator.BuildSteps([3, 1]);
        var pick = steps.First(s => s.Action == "pick");
        Assert.Equal(1, StateOf(pick).Key);
        Assert.Equal("hole", StateOf(pick).Marks["1"]);
        var shift = steps.First(s => s.Action == "shift");
        Assert.Equal([3, 3], StateOf(shift).Array);   // memory really holds the copy
        Assert.Equal("hole", StateOf(shift).Marks["0"]);
        Assert.Equal([1, 3], StateOf(steps.First(s => s.Action == "insert")).Array);
    }

    [Fact]
    public void Insertion_sort_counts_inversions_as_shifts()
    {
        int[] input = [5, 2, 8, 1, 9, 3];
        var inversions = 0;
        for (var i = 0; i < input.Length; i++)
            for (var j = i + 1; j < input.Length; j++)
                if (input[i] > input[j]) inversions++;
        Assert.Equal(inversions, InsertionSortGenerator.BuildSteps(input)[^1].Counters["shifts"]);
    }

    // ---------- Linear Search ----------

    [Fact]
    public void Linear_search_finds_the_first_match()
    {
        var steps = LinearSearchGenerator.BuildSteps([7, 3, 9, 1, 9], 9);
        AssertWellFormed(steps, 4);
        Assert.Equal("found", steps[^1].Action);
        Assert.Equal([2], steps[^1].Targets);
        Assert.Equal(3, steps[^1].Counters["comparisons"]);
        Assert.Equal("found", StateOf(steps[^1]).Marks["2"]);
        Assert.Equal("visited", StateOf(steps[^1]).Marks["0"]);
    }

    [Fact]
    public void Linear_search_reports_not_found_after_checking_everything()
    {
        var steps = LinearSearchGenerator.BuildSteps([7, 3, 9], 4);
        Assert.Equal("notFound", steps[^1].Action);
        Assert.Equal(3, steps[^1].Counters["comparisons"]);
        Assert.Equal(4, steps[^1].CodeLine);
    }

    // ---------- Binary Search ----------

    [Theory]
    [InlineData(23, 5)]
    [InlineData(2, 0)]
    [InlineData(91, 9)]
    [InlineData(16, 4)]
    public void Binary_search_finds_each_value(int target, int expectedIndex)
    {
        int[] a = [2, 5, 8, 12, 16, 23, 38, 56, 72, 91];
        var steps = BinarySearchGenerator.BuildSteps(a, target);
        AssertWellFormed(steps, 7);
        Assert.Equal("found", steps[^1].Action);
        Assert.Equal([expectedIndex], steps[^1].Targets);
        Assert.True(steps[^1].Counters["comparisons"] <= 4);   // ⌈log2(10+1)⌉
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    [InlineData(99)]
    public void Binary_search_not_found_ends_with_an_empty_range(int target)
    {
        var steps = BinarySearchGenerator.BuildSteps([2, 5, 8, 12, 16, 23, 38, 56, 72, 91], target);
        Assert.Equal("notFound", steps[^1].Action);
        Assert.Empty(StateOf(steps[^1]).Range!);
    }

    [Fact]
    public void Binary_search_halves_the_range()
    {
        var steps = BinarySearchGenerator.BuildSteps([2, 5, 8, 12, 16, 23, 38, 56, 72, 91], 72);
        var ranges = steps.Where(s => s.Action is "goRight" or "goLeft").Select(s => StateOf(s).Range!).ToList();
        Assert.Equal([5, 9], ranges[0]);   // mid 4 holds 16 < 72
        Assert.Equal([8, 9], ranges[1]);   // mid 7 holds 56 < 72
    }

    // ---------- Validation ----------

    [Theory]
    [InlineData("""{"array":[3,1,2]}""", null)]
    [InlineData("""{"array":[1]}""", "between 2 and 10")]
    [InlineData("""{"array":[1,2,3,4,5,6,7,8,9,10,11]}""", "between 2 and 10")]
    [InlineData("""{"array":[1,"x"]}""", "whole numbers")]
    [InlineData("""{"array":[0,5]}""", "from 1 to 99")]
    public void Sorting_inputs_are_validated(string json, string? error)
    {
        foreach (IStepGenerator gen in new IStepGenerator[] { new SelectionSortGenerator(), new InsertionSortGenerator() })
        {
            var r = gen.Validate(Input(json));
            if (error is null) Assert.True(r.IsValid);
            else Assert.Contains(error, r.Errors[0]);
        }
    }

    [Theory]
    [InlineData("""{"array":[3,1,2],"target":2}""", null)]
    [InlineData("""{"array":[3,1,2]}""", "number to search for")]
    [InlineData("""{"array":[3,1,2],"target":"2"}""", "number to search for")]
    [InlineData("""{"array":[3,1,2],"target":100}""", "from 1 to 99")]
    public void Linear_search_input_is_validated(string json, string? error)
    {
        var r = new LinearSearchGenerator().Validate(Input(json));
        if (error is null) Assert.True(r.IsValid);
        else Assert.Contains(error, r.Errors[0]);
    }

    [Fact]
    public void Binary_search_rejects_an_unsorted_list()
    {
        var r = new BinarySearchGenerator().Validate(Input("""{"array":[3,1,2],"target":2}"""));
        Assert.Contains("sorted", r.Errors[0]);
        Assert.True(new BinarySearchGenerator().Validate(Input("""{"array":[1,2,2,3],"target":2}""")).IsValid);
    }

    [Fact]
    public void Generators_are_discovered_by_the_registry()
    {
        var keys = typeof(IStepGenerator).Assembly.GetTypes()
            .Where(t => typeof(IStepGenerator).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
            .Select(t => ((IStepGenerator)Activator.CreateInstance(t)!).TopicKey)
            .ToList();
        Assert.Contains("dsa.sorting.selection", keys);
        Assert.Contains("dsa.sorting.insertion", keys);
        Assert.Contains("dsa.searching.linear", keys);
        Assert.Contains("dsa.searching.binary", keys);
    }
}
