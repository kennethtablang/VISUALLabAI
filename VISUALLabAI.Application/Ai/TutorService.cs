using System.Text.Encodings.Web;
using System.Text.Json;
using VISUALLabAI.Application.Catalog;
using VISUALLabAI.Application.Common;
using VISUALLabAI.Application.Visualization;
using VISUALLabAI.Domain.Ai;

namespace VISUALLabAI.Application.Ai;

/// <summary>Who is asking, as far as the AI features care. Never sent to a provider (GW-P1).</summary>
public sealed record AiCaller(int UserId, bool QuotaExempt, int? PreferredModelId);

/// <summary>Builds AI-01 (Explain This Step) and AI-02 (Ask About This Step) requests from verified step state.</summary>
public interface ITutorService
{
    Task<ServiceResult<AiRequest>> BuildExplainAsync(TutorStepRequest req, AiCaller caller, CancellationToken ct);
    Task<ServiceResult<AiRequest>> BuildChatAsync(TutorChatRequest req, AiCaller caller, CancellationToken ct);
}

public sealed class TutorService(IStepGeneratorRegistry generators, ICatalogQueries catalog) : ITutorService
{
    public const string ExplainTemplate = "explain-step";
    public const string ChatTemplate = "ask-step";

    public static readonly IReadOnlyList<string> Levels = ["Beginner", "Standard", "Technical"];
    public static readonly IReadOnlyList<string> Languages = ["English", "Filipino"];

    // Prompt text, not HTML: keep characters like + and < readable (and cheaper in tokens).
    private static readonly JsonSerializerOptions Compact = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public Task<ServiceResult<AiRequest>> BuildExplainAsync(TutorStepRequest req, AiCaller caller, CancellationToken ct) =>
        BuildAsync(req.TopicKey, req.Input, req.StepIndex, req.Level, req.Language, question: null, caller, ct);

    public Task<ServiceResult<AiRequest>> BuildChatAsync(TutorChatRequest req, AiCaller caller, CancellationToken ct)
    {
        var question = PromptText.FenceUserInput(req.Question ?? "");
        if (question.Length < 2)
            return Task.FromResult(ServiceResult<AiRequest>.Fail(ServiceError.Invalid, "Type a question about this step."));
        return BuildAsync(req.TopicKey, req.Input, req.StepIndex, req.Level, req.Language, question, caller, ct);
    }

    private async Task<ServiceResult<AiRequest>> BuildAsync(
        string topicKey, JsonElement input, int stepIndex, string? level, string? language, string? question,
        AiCaller caller, CancellationToken ct)
    {
        if (!generators.TryGet(topicKey, out var generator))
            return ServiceResult<AiRequest>.Fail(ServiceError.NotFound, "This topic has no visualizer yet.");

        var validation = generator.Validate(input);
        if (!validation.IsValid)
            return ServiceResult<AiRequest>.Fail(ServiceError.Invalid, validation.Errors[0]);

        var seq = generator.Generate(input);
        if (stepIndex < 0 || stepIndex >= seq.TotalSteps)
            return ServiceResult<AiRequest>.Fail(ServiceError.Invalid, "That step doesn't exist for this input.");

        var topic = await catalog.GetTopicByVisualizerKeyAsync(topicKey, ct);
        var step = seq.Steps[stepIndex];
        var prev = stepIndex > 0 ? seq.Steps[stepIndex - 1] : null;
        level = Levels.FirstOrDefault(l => l.Equals(level, StringComparison.OrdinalIgnoreCase)) ?? "Standard";
        language = Languages.FirstOrDefault(l => l.Equals(language, StringComparison.OrdinalIgnoreCase)) ?? "English";

        var vars = new Dictionary<string, string>
        {
            ["topicTitle"] = topic?.Title ?? topicKey,
            ["subjectName"] = topic?.SubjectName ?? "",
            ["stepIndex"] = (stepIndex + 1).ToString(),
            ["totalSteps"] = seq.TotalSteps.ToString(),
            ["action"] = step.Action,
            ["codeLineText"] = CodeLine(seq, step.CodeLine),
            ["narration"] = step.Narration,
            ["compactStateJson"] = Snapshot(step),
            ["compactPrevStateJson"] = prev is null ? "(none: this is the first step)" : Snapshot(prev),
            ["level"] = level,
            ["language"] = language,
            ["question"] = question ?? "",
        };

        var discriminator = $"{topicKey}|{seq.InputHash}|{stepIndex}";
        if (question is not null) discriminator += "|" + PromptText.NormalizeQuestion(question);

        return ServiceResult<AiRequest>.Success(new AiRequest
        {
            Feature = question is null ? AiFeature.Narration : AiFeature.Chat,
            TemplateKey = question is null ? ExplainTemplate : ChatTemplate,
            Variables = vars,
            CacheDiscriminator = discriminator,
            Level = level,
            Language = language,
            TopicKey = topicKey,
            UserId = caller.UserId,
            QuotaExempt = caller.QuotaExempt,
            PreferredModelId = caller.PreferredModelId,
        });
    }

    private static string CodeLine(StepSequence seq, int line) =>
        line > 0 && seq.Code.TryGetValue("pseudo", out var lines) && line <= lines.Count
            ? $"{line}: {lines[line - 1].Trim()}"
            : "(none)";

    /// <summary>Compact state for the prompt (GW-12): only what the step shows.</summary>
    private static string Snapshot(Step s) => JsonSerializer.Serialize(new
    {
        s.Action,
        s.Targets,
        s.Variables,
        State = (object)s.State,
        s.Counters,
    }, Compact);
}
