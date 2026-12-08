namespace VISUALLabAI.Application.Visualization;

public interface IStepGeneratorRegistry
{
    bool TryGet(string topicKey, out IStepGenerator generator);
    IReadOnlyCollection<string> Keys { get; }
}

/// <summary>Looks generators up by topic key. Duplicate keys fail fast at startup.</summary>
public sealed class StepGeneratorRegistry : IStepGeneratorRegistry
{
    private readonly Dictionary<string, IStepGenerator> _byKey;

    public StepGeneratorRegistry(IEnumerable<IStepGenerator> generators)
    {
        _byKey = new Dictionary<string, IStepGenerator>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in generators)
        {
            if (!_byKey.TryAdd(g.TopicKey, g))
                throw new InvalidOperationException($"Two step generators share the topic key '{g.TopicKey}'.");
        }
    }

    public IReadOnlyCollection<string> Keys => _byKey.Keys;

    public bool TryGet(string topicKey, out IStepGenerator generator) =>
        _byKey.TryGetValue(topicKey, out generator!);
}
