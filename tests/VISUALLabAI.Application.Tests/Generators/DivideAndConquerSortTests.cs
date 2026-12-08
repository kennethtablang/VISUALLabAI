using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Generators;

public class DivideAndConquerSortTests
{
    public static TheoryData<int[]> Arrays => new()
    {
        { [38, 27, 43, 3, 9, 82, 10] },
        { [1, 2, 3, 4, 5] },
        { [9, 8, 7, 6, 5, 4, 3, 2, 1, 1] },
        { [4, 4, 4] },
        { [2, 1] },
    };

    private static void AssertWellFormed(List<Step> steps)
    {
        Assert.Equal("start", steps[0].Action);
        Assert.Equal("done", steps[^1].Action);
        for (var i = 0; i < steps.Count; i++)
        {
            Assert.Equal(i, steps[i].Index);
            Assert.InRange(steps[i].CodeLine, 0, 8);
            Assert.False(string.IsNullOrWhiteSpace(steps[i].Narration));
        }
    }

    // ---------- Merge Sort ----------

    [Theory, MemberData(nameof(Arrays))]
    public void Merge_sort_sorts(int[] input)
    {
        var steps = MergeSortGenerator.BuildSteps(input);
        AssertWellFormed(steps);
        var last = (MergeState)steps[^1].State;
        Assert.Equal(input.Order().ToArray(), last.Array);
        Assert.Equal(Enumerable.Range(0, input.Length), last.Sorted);
    }

    [Fact]
    public void Merge_sort_writes_n_log_n_values_and_splits_n_minus_1_times()
    {
        int[] input = [5, 2, 8, 1, 9, 3, 7, 4];
        var steps = MergeSortGenerator.BuildSteps(input);
        Assert.Equal(7, steps.Count(s => s.Action == "split"));
        Assert.Equal(7, steps.Count(s => s.Action == "mergeStart"));
        Assert.Equal(24, steps[^1].Counters["writes"]);   // 8 values × 3 levels
    }

    [Fact]
    public void Merge_step_shows_both_halves_and_the_next_values()
    {
        var steps = MergeSortGenerator.BuildSteps([3, 1]);
        var compare = steps.First(s => s.Action == "compare");
        var halves = ((MergeState)compare.State).Halves!;
        Assert.Equal([3], halves.Left);
        Assert.Equal([1], halves.Right);
        Assert.Equal((0, 0), (halves.I, halves.J));
        var write = steps.First(s => s.Action == "write");
        Assert.Equal(1, ((MergeState)write.State).Array[0]);
        Assert.Equal(1, ((MergeState)write.State).Halves!.J);
    }

    [Fact]
    public void Merge_sort_is_stable_on_equal_values()
    {
        // The comparison uses ≤, so equal values are taken from the left half first.
        var steps = MergeSortGenerator.BuildSteps([2, 2]);
        Assert.Contains("take 2 from the left half", steps.First(s => s.Action == "compare").Narration);
    }

    // ---------- Quick Sort ----------

    [Theory, MemberData(nameof(Arrays))]
    public void Quick_sort_sorts_and_places_every_index(int[] input)
    {
        var steps = QuickSortGenerator.BuildSteps(input);
        AssertWellFormed(steps);
        var last = (ArrayState)steps[^1].State;
        Assert.Equal(input.Order().ToArray(), last.Array);
        var placed = steps.Where(s => s.Action is "place" or "single").Select(s => s.Targets[0]).Order();
        Assert.Equal(Enumerable.Range(0, input.Length), placed);
    }

    [Fact]
    public void Each_placed_pivot_is_in_its_final_position()
    {
        int[] input = [10, 80, 30, 90, 40, 50, 70];
        var final = input.Order().ToArray();
        foreach (var place in QuickSortGenerator.BuildSteps(input).Where(s => s.Action == "place"))
        {
            var state = (ArrayState)place.State;
            Assert.Equal(final[place.Targets[0]], state.Array[place.Targets[0]]);
        }
    }

    [Fact]
    public void Quick_sort_on_sorted_input_hits_the_worst_case()
    {
        var steps = QuickSortGenerator.BuildSteps([1, 2, 3, 4, 5, 6]);
        Assert.Equal(15, steps[^1].Counters["comparisons"]);   // n(n−1)/2
    }

    [Fact]
    public void Quick_sort_marks_the_pivot_and_limits_the_range()
    {
        var pivot = QuickSortGenerator.BuildSteps([10, 80, 30, 90, 40, 50, 70]).First(s => s.Action == "pivot");
        var state = (ArrayState)pivot.State;
        Assert.Equal("pivot", state.Marks["6"]);
        Assert.Equal([0, 6], state.Range!);
        Assert.Equal(70, pivot.Variables["pivot"]);
    }

    [Fact]
    public void Validation_matches_the_other_sorts()
    {
        var json = System.Text.Json.JsonDocument.Parse("""{"array":[1,2,3,4,5,6,7,8,9,10,11]}""").RootElement;
        Assert.Contains("between 2 and 10", new MergeSortGenerator().Validate(json).Errors[0]);
        Assert.Contains("between 2 and 10", new QuickSortGenerator().Validate(json).Errors[0]);
    }
}
