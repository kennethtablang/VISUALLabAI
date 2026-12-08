using System.Text.Json;

namespace VISUALLabAI.Application.Visualization;

/// <summary>
/// Deterministic producer of visualization steps for one topic (SRS §9.4).
/// "Deterministic truth, AI explanation": the AI never decides what the state is.
/// Adding a topic = one implementation of this interface + a client renderer + a database row (NFR-MNT-01).
/// </summary>
public interface IStepGenerator
{
    /// <summary>e.g. "dsa.sorting.bubble". Matches <c>Topic.VisualizerKey</c>.</summary>
    string TopicKey { get; }

    ValidationResult Validate(JsonElement input);

    /// <summary>Must only be called with input that passed <see cref="Validate"/>.</summary>
    StepSequence Generate(JsonElement input);
}
