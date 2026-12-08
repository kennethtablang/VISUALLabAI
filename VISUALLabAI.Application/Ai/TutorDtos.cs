using System.Text.Json;

namespace VISUALLabAI.Application.Ai;

/// <summary>
/// The browser names the topic, its input and the step; the server regenerates the verified state itself,
/// so the AI never sees state a client made up (AI-R1).
/// </summary>
public sealed record TutorStepRequest(string TopicKey, JsonElement Input, int StepIndex, string? Level, string? Language);

public sealed record TutorChatRequest(string TopicKey, JsonElement Input, int StepIndex, string? Level, string? Language, string Question);

public sealed record AiAnswerDto(
    string Text,
    string Provider,
    string Model,
    bool FromCache,
    bool WasFallback,
    int? QuotaRemaining,
    long? CacheId);

public sealed record AiFeedbackRequest(long CacheId, bool Helpful, string? Comment);

public sealed record AiPreferenceRequest(int? ModelId);
