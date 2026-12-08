using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Tests.Visualization;

public class StepGeneratorRegistryTests
{
    private sealed class FakeGenerator(string key) : IStepGenerator
    {
        public string TopicKey => key;
        public ValidationResult Validate(JsonElement input) => ValidationResult.Ok;
        public StepSequence Generate(JsonElement input) => throw new NotSupportedException();
    }

    [Fact]
    public void Lookup_is_case_insensitive()
    {
        var registry = new StepGeneratorRegistry([new FakeGenerator("dsa.sorting.bubble")]);
        Assert.True(registry.TryGet("DSA.Sorting.Bubble", out _));
        Assert.False(registry.TryGet("dsa.sorting.quick", out _));
    }

    [Fact]
    public void Duplicate_keys_fail_fast()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            new StepGeneratorRegistry([new FakeGenerator("x"), new FakeGenerator("X")]));
        Assert.Contains("'X'", ex.Message);
    }

    [Fact]
    public void AddVisuaLabApplication_discovers_generators_in_the_assembly()
    {
        using var sp = new ServiceCollection().AddVisuaLabApplication().BuildServiceProvider();
        var registry = sp.GetRequiredService<IStepGeneratorRegistry>();

        Assert.True(registry.TryGet("dsa.sorting.bubble", out var g));
        Assert.IsType<BubbleSortGenerator>(g);
    }
}
