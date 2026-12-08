using System.Text.Json;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Generators;

public class BubbleSortGeneratorTests
{
    private readonly BubbleSortGenerator _gen = new();

    private static JsonElement Input(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static BarArrayState StateOf(Step s) => (BarArrayState)s.State;

    // ---------- Validation (FR-VIS-11) ----------

    [Theory]
    [InlineData("""{"array":[5,2,8,1,9,3]}""")]
    [InlineData("""{"array":[1,99]}""")]
    [InlineData("""{"array":[1,2,3,4,5,6,7,8]}""")]
    public void Validate_accepts_valid_input(string json) =>
        Assert.True(_gen.Validate(Input(json)).IsValid);

    [Theory]
    [InlineData("""[1,2,3]""", "list of numbers")]
    [InlineData("""{"values":[1,2]}""", "list of numbers")]
    [InlineData("""{"array":"1,2"}""", "list of numbers")]
    [InlineData("""{"array":[]}""", "between 2 and 8")]
    [InlineData("""{"array":[4]}""", "between 2 and 8")]
    [InlineData("""{"array":[1,2,3,4,5,6,7,8,9]}""", "between 2 and 8")]
    [InlineData("""{"array":[1,"2"]}""", "whole numbers")]
    [InlineData("""{"array":[1,2.5]}""", "whole numbers")]
    [InlineData("""{"array":[0,5]}""", "from 1 to 99")]
    [InlineData("""{"array":[5,100]}""", "from 1 to 99")]
    public void Validate_rejects_bad_input_with_friendly_message(string json, string expected)
    {
        var result = _gen.Validate(Input(json));
        Assert.False(result.IsValid);
        Assert.Contains(expected, result.Errors[0]);
    }

    // ---------- Correctness ----------

    [Theory]
    [InlineData(new[] { 5, 2, 8, 1, 9, 3 })]
    [InlineData(new[] { 1, 2, 3, 4 })]
    [InlineData(new[] { 9, 8, 7, 6, 5, 4, 3, 2 })]
    [InlineData(new[] { 3, 1, 3, 1, 2 })]
    [InlineData(new[] { 2, 1 })]
    [InlineData(new[] { 7, 7 })]
    public void Final_state_is_sorted_and_fully_marked(int[] input)
    {
        var last = BubbleSortGenerator.BuildSteps(input)[^1];
        var state = StateOf(last);

        Assert.Equal("done", last.Action);
        Assert.Equal(input.Order().ToArray(), state.Array);
        Assert.Equal(0, state.SortedFrom);
    }

    [Fact]
    public void Design_example_has_29_steps_15_comparisons_7_swaps()
    {
        var seq = _gen.Generate(Input("""{"array":[5,2,8,1,9,3]}"""));

        Assert.Equal(29, seq.TotalSteps);                     // matches "1 / 29" in the design
        Assert.Equal(15, seq.Steps[^1].Counters["comparisons"]);
        Assert.Equal(7, seq.Steps[^1].Counters["swaps"]);
        Assert.Equal("Done. Sorted in 15 comparisons and 7 swaps.", seq.Steps[^1].Narration);
    }

    [Theory]
    [InlineData(new[] { 5, 2, 8, 1, 9, 3 })]
    [InlineData(new[] { 9, 8, 7, 6, 5, 4, 3, 2 })]
    [InlineData(new[] { 1, 2, 3 })]
    public void Step_count_is_start_plus_compares_plus_swaps_plus_passes_plus_done(int[] input)
    {
        var n = input.Length;
        var steps = BubbleSortGenerator.BuildSteps(input);
        var swaps = steps[^1].Counters["swaps"];

        Assert.Equal(1 + n * (n - 1) / 2 + swaps + (n - 1) + 1, steps.Count);
    }

    [Fact]
    public void Reversed_input_is_the_worst_case_every_comparison_swaps()
    {
        var last = BubbleSortGenerator.BuildSteps([8, 7, 6, 5, 4, 3, 2, 1])[^1];
        Assert.Equal(28, last.Counters["comparisons"]);
        Assert.Equal(28, last.Counters["swaps"]);
    }

    [Fact]
    public void Already_sorted_input_never_swaps()
    {
        var steps = BubbleSortGenerator.BuildSteps([1, 2, 3, 4, 5]);
        Assert.DoesNotContain(steps, s => s.Action == "swap");
    }

    [Fact]
    public void Equal_values_are_never_swapped_so_the_sort_is_stable()
    {
        var steps = BubbleSortGenerator.BuildSteps([4, 4, 2, 4, 2]);
        foreach (var swap in steps.Where(s => s.Action == "swap"))
        {
            var before = StateOf(steps[swap.Index - 1]).Array;   // the compare step
            Assert.True(before[swap.Targets[0]] > before[swap.Targets[1]]);
        }
    }

    // ---------- Contract (SRS §8.3) ----------

    [Fact]
    public void Steps_are_indexed_in_order_and_counters_never_decrease()
    {
        var steps = BubbleSortGenerator.BuildSteps([5, 2, 8, 1, 9, 3]);
        for (var k = 0; k < steps.Count; k++)
        {
            Assert.Equal(k, steps[k].Index);
            Assert.False(string.IsNullOrWhiteSpace(steps[k].Narration));
            Assert.InRange(steps[k].CodeLine, 0, 5);
            if (k == 0) continue;
            Assert.True(steps[k].Counters["comparisons"] >= steps[k - 1].Counters["comparisons"]);
            Assert.True(steps[k].Counters["swaps"] >= steps[k - 1].Counters["swaps"]);
        }
    }

    [Fact]
    public void Every_step_owns_its_snapshot_so_stepping_back_is_exact()
    {
        var steps = BubbleSortGenerator.BuildSteps([3, 2, 1]);
        var arrays = steps.Select(s => StateOf(s).Array).ToList();

        Assert.Equal(arrays.Count, arrays.Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.Equal([3, 2, 1], arrays[0]);                   // first state untouched by later swaps
    }

    [Fact]
    public void Compare_and_swap_steps_target_the_pair_and_highlight_the_right_line()
    {
        var steps = BubbleSortGenerator.BuildSteps([2, 1]);

        Assert.Collection(steps,
            s => Assert.Equal(("start", 0), (s.Action, s.CodeLine)),
            s => { Assert.Equal(("compare", 3), (s.Action, s.CodeLine)); Assert.Equal([0, 1], s.Targets); Assert.True(s.Predictable); },
            s => { Assert.Equal(("swap", 4), (s.Action, s.CodeLine)); Assert.Equal([1, 2], StateOf(s).Array); },
            s => Assert.Equal(("markSorted", 5), (s.Action, s.CodeLine)),
            s => Assert.Equal(("done", 0), (s.Action, s.CodeLine)));
    }

    [Fact]
    public void Variables_panel_shows_pair_values_during_compare_and_nulls_otherwise()
    {
        var steps = BubbleSortGenerator.BuildSteps([5, 2]);
        var compare = steps[1];

        Assert.Equal(2, compare.Variables["n"]);
        Assert.Equal(0, compare.Variables["i"]);
        Assert.Equal(0, compare.Variables["j"]);
        Assert.Equal(5, compare.Variables["A[j]"]);
        Assert.Equal(2, compare.Variables["A[j+1]"]);
        Assert.Null(steps[0].Variables["j"]);
        Assert.Null(steps[^1].Variables["A[j]"]);
    }

    [Fact]
    public void Code_listings_exist_for_every_language_with_aligned_line_counts()
    {
        var seq = _gen.Generate(Input("""{"array":[2,1]}"""));

        Assert.Equal(["csharp", "java", "pseudo"], seq.Code.Keys.Order());
        Assert.All(seq.Code.Values, lines => Assert.Equal(5, lines.Count));
    }

    [Fact]
    public void Same_input_gives_the_same_hash_and_different_input_a_different_one()
    {
        var a = _gen.Generate(Input("""{"array":[3,1,2]}"""));
        var b = _gen.Generate(Input("""{"array":[3,1,2]}"""));
        var c = _gen.Generate(Input("""{"array":[3,2,1]}"""));

        Assert.Equal(a.InputHash, b.InputHash);
        Assert.NotEqual(a.InputHash, c.InputHash);
    }
}
