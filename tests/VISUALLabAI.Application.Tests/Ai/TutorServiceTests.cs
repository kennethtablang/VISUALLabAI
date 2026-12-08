using System.Text.Json;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Application.Catalog;
using VISUALLabAI.Application.Common;
using VISUALLabAI.Application.Generators.Dsa;
using VISUALLabAI.Application.Visualization;
using VISUALLabAI.Domain.Ai;

namespace VISUALLabAI.Application.Tests.Ai;

public class TutorServiceTests
{
    private sealed class FakeCatalog : ICatalogQueries
    {
        public Task<NavTreeDto> GetNavTreeAsync(bool includeDrafts, CancellationToken ct) => throw new NotSupportedException();
        public Task<TopicDetailDto?> GetTopicAsync(string s, string t, bool d, CancellationToken ct) => throw new NotSupportedException();
        public Task<TopicRefDto?> GetTopicByVisualizerKeyAsync(string key, CancellationToken ct) =>
            Task.FromResult<TopicRefDto?>(new TopicRefDto("Bubble Sort", "Data Structures & Algorithms"));
    }

    private static readonly TutorService Tutor =
        new(new StepGeneratorRegistry([new BubbleSortGenerator()]), new FakeCatalog());

    private static readonly AiCaller Student = new(UserId: 7, QuotaExempt: false, PreferredModelId: null);

    private static JsonElement Input(params int[] values) =>
        JsonSerializer.SerializeToElement(new { array = values });

    [Fact] // AI-R1: the state comes from the server's own generator
    public async Task Explain_uses_the_verified_step_state()
    {
        var input = Input(5, 2, 8, 1, 9, 3);
        var expected = new BubbleSortGenerator().Generate(input).Steps[2];

        var r = await Tutor.BuildExplainAsync(new TutorStepRequest("dsa.sorting.bubble", input, 2, "technical", null), Student, default);

        Assert.True(r.Ok);
        var req = r.Value!;
        Assert.Equal(AiFeature.Narration, req.Feature);
        Assert.Equal(TutorService.ExplainTemplate, req.TemplateKey);
        Assert.Equal("3", req.Variables["stepIndex"]);           // 1-based for people
        Assert.Equal("Technical", req.Level);                     // normalized
        Assert.Equal("English", req.Language);
        Assert.Equal(expected.Action, req.Variables["action"]);
        Assert.Equal("Bubble Sort", req.Variables["topicTitle"]);
        Assert.Contains("\"array\":", req.Variables["compactStateJson"]);
        Assert.StartsWith(expected.CodeLine + ":", req.Variables["codeLineText"]);
    }

    [Fact]
    public async Task Same_step_and_input_share_a_cache_discriminator()
    {
        var a = await Tutor.BuildExplainAsync(new TutorStepRequest("dsa.sorting.bubble", Input(3, 1, 2), 1, null, null), Student, default);
        var b = await Tutor.BuildExplainAsync(new TutorStepRequest("dsa.sorting.bubble", Input(3, 1, 2), 1, null, null), Student, default);
        var c = await Tutor.BuildExplainAsync(new TutorStepRequest("dsa.sorting.bubble", Input(3, 1, 2), 2, null, null), Student, default);

        Assert.Equal(a.Value!.CacheDiscriminator, b.Value!.CacheDiscriminator);
        Assert.NotEqual(a.Value.CacheDiscriminator, c.Value!.CacheDiscriminator);
    }

    [Fact]
    public async Task Chat_masks_personal_data_in_the_question()
    {
        var r = await Tutor.BuildChatAsync(new TutorChatRequest("dsa.sorting.bubble", Input(3, 1, 2), 1, null, null,
            "I'm juan@school.edu.ph, why swap?"), Student, default);

        Assert.Equal(AiFeature.Chat, r.Value!.Feature);
        Assert.Equal("I'm [email], why swap?", r.Value.Variables["question"]);
        Assert.DoesNotContain("juan", r.Value.CacheDiscriminator);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(999)]
    public async Task A_step_outside_the_sequence_is_rejected(int step)
    {
        var r = await Tutor.BuildExplainAsync(new TutorStepRequest("dsa.sorting.bubble", Input(3, 1, 2), step, null, null), Student, default);
        Assert.Equal(ServiceError.Invalid, r.Error);
    }

    [Fact]
    public async Task Invalid_input_and_unknown_topics_are_rejected()
    {
        var bad = await Tutor.BuildExplainAsync(new TutorStepRequest("dsa.sorting.bubble", Input(1), 0, null, null), Student, default);
        var unknown = await Tutor.BuildExplainAsync(new TutorStepRequest("dsa.nope", Input(3, 1), 0, null, null), Student, default);

        Assert.Equal(ServiceError.Invalid, bad.Error);
        Assert.Equal(ServiceError.NotFound, unknown.Error);
    }

    [Fact]
    public async Task An_empty_question_is_rejected()
    {
        var r = await Tutor.BuildChatAsync(new TutorChatRequest("dsa.sorting.bubble", Input(3, 1, 2), 0, null, null, "  "), Student, default);
        Assert.Equal(ServiceError.Invalid, r.Error);
    }
}
