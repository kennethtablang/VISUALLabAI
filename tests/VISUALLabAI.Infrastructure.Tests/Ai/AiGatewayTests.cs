using Microsoft.EntityFrameworkCore;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Domain.Ai;
using VISUALLabAI.Infrastructure.Ai;

namespace VISUALLabAI.Infrastructure.Tests.Ai;

public sealed class AiGatewayTests : IDisposable
{
    private readonly GatewayHarness h = new();

    public void Dispose() => h.Dispose();

    [Fact]
    public async Task Answers_from_the_first_provider_and_logs_the_request()
    {
        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal(AiFailure.None, outcome.Failure);
        Assert.Equal("Answer from A", outcome.Result!.Text);
        Assert.Equal("Provider A", outcome.Result.ProviderName);
        Assert.False(outcome.Result.FromCache);
        Assert.Equal(29, outcome.Result.QuotaRemaining);
        var log = Assert.Single(h.Logs());
        Assert.Equal(AiLogStatus.Ok, log.Status);
        Assert.Equal(40, log.PromptTokens);
        Assert.Equal(16, log.UserPseudoId.Length);
    }

    [Fact] // AC-GW-02
    public async Task A_429_falls_back_to_the_next_provider_and_logs_both_attempts()
    {
        h.Clients.Behaviours["model-a"] = () => throw FakeChatClients.RateLimited();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal("Answer from B", outcome.Result!.Text);
        Assert.True(outcome.Result.WasFallback);
        var logs = h.Logs();
        Assert.Equal(2, logs.Count);
        Assert.Equal(AiLogStatus.RateLimited, logs[0].Status);
        Assert.Equal(AiLogStatus.Ok, logs[1].Status);
        Assert.True(logs[1].WasFallback);
        Assert.Single(logs.Select(l => l.RequestId).Distinct());
    }

    [Fact]
    public async Task Server_errors_also_fall_back()
    {
        h.Clients.Behaviours["model-a"] = () => throw FakeChatClients.ServerError();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal("Provider B", outcome.Result!.ProviderName);
        Assert.Equal(AiLogStatus.ServerError, h.Logs()[0].Status);
    }

    [Fact] // AC-GW-05
    public async Task A_cached_answer_calls_no_provider_and_costs_no_quota()
    {
        await h.Gateway().CompleteAsync(h.Request(), default);
        var callsBefore = h.Clients.Calls.Count;
        var usedBefore = h.QuotaUsed();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.True(outcome.Result!.FromCache);
        Assert.Equal("Answer from A", outcome.Result.Text);
        Assert.Equal(callsBefore, h.Clients.Calls.Count);
        Assert.Equal(usedBefore, h.QuotaUsed());
        Assert.Equal(AiLogStatus.CacheHit, h.Logs()[^1].Status);
        Assert.Equal(1, h.Db.AiResponseCache.AsNoTracking().Single().HitCount);
    }

    [Fact]
    public async Task Different_level_or_question_is_a_different_cache_entry()
    {
        await h.Gateway().CompleteAsync(h.Request(), default);
        var technical = h.Request() with { Level = "Technical" };

        var outcome = await h.Gateway().CompleteAsync(technical, default);

        Assert.False(outcome.Result!.FromCache);
        Assert.Equal(2, h.Clients.Calls.Count);
    }

    [Fact] // GW-04
    public async Task A_daily_limit_blocks_the_model_until_reset_without_retrying_it()
    {
        h.Clients.Behaviours["model-a"] = () => throw FakeChatClients.DailyLimit();

        await h.Gateway().CompleteAsync(h.Request("q1"), default);
        await h.Gateway().CompleteAsync(h.Request("q2"), default);

        Assert.Equal(["model-a", "model-b", "model-b"], h.Clients.Calls);
        Assert.Equal(AiLogStatus.DailyLimit, h.Logs()[0].Status);
        var blocked = h.Runtime.BlockedUntil(h.ModelA.AiModelId, h.Clock.GetUtcNow().UtcDateTime);
        Assert.NotNull(blocked);
        Assert.Equal(new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc), blocked!.Value.Until);   // provider A resets at UTC midnight

        h.Clock.Advance(TimeSpan.FromHours(23));   // past midnight UTC
        h.Clients.Behaviours["model-a"] = () => "A is back";
        var outcome = await h.Gateway().CompleteAsync(h.Request("q3"), default);
        Assert.Equal("A is back", outcome.Result!.Text);
    }

    [Fact] // GW-03
    public async Task A_model_at_its_per_minute_limit_is_skipped_before_sending()
    {
        h.Db.AiModels.Single(m => m.AiModelId == h.ModelA.AiModelId).RpmLimit = 1;
        h.Save();

        await h.Gateway().CompleteAsync(h.Request("q1"), default);
        var second = await h.Gateway().CompleteAsync(h.Request("q2"), default);

        Assert.Equal("Provider B", second.Result!.ProviderName);
        Assert.Equal(["model-a", "model-b"], h.Clients.Calls);
    }

    [Fact] // GW-03, counted from the log so it survives restarts
    public async Task A_model_at_its_daily_cap_is_skipped_before_sending()
    {
        h.Db.AiModels.Single(m => m.AiModelId == h.ModelA.AiModelId).RpdLimit = 1;
        h.Save();

        await h.Gateway().CompleteAsync(h.Request("q1"), default);
        var second = await h.Gateway().CompleteAsync(h.Request("q2"), default);

        Assert.Equal("Provider B", second.Result!.ProviderName);
        Assert.Equal(["model-a", "model-b"], h.Clients.Calls);
    }

    [Fact] // GW-07
    public async Task Students_stop_at_the_daily_quota_but_staff_do_not()
    {
        h.Db.AiSettings.Single().DailyStudentLimit = 1;
        h.Save();

        var first = await h.Gateway().CompleteAsync(h.Request("q1"), default);
        var second = await h.Gateway().CompleteAsync(h.Request("q2"), default);
        var staff = await h.Gateway().CompleteAsync(h.Request("q3", staff: true), default);

        Assert.Equal(0, first.Result!.QuotaRemaining);
        Assert.Equal(AiFailure.QuotaExceeded, second.Failure);
        Assert.Contains("1 AI requests", second.Message);
        Assert.Null(staff.Result!.QuotaRemaining);
        Assert.Equal(2, h.Clients.Calls.Count);
    }

    [Fact] // GW-07: cached answers keep working after the quota is used up
    public async Task Cached_answers_still_load_after_the_quota_is_used()
    {
        h.Db.AiSettings.Single().DailyStudentLimit = 1;
        h.Save();
        await h.Gateway().CompleteAsync(h.Request("q1"), default);

        var again = await h.Gateway().CompleteAsync(h.Request("q1"), default);

        Assert.True(again.Result!.FromCache);
    }

    [Fact] // GW-10, AC-GW-10
    public async Task When_nothing_is_reachable_the_result_is_unavailable_and_logged()
    {
        h.Clients.Behaviours["model-a"] = () => throw FakeChatClients.Unreachable();
        h.Clients.Behaviours["model-b"] = () => throw FakeChatClients.Unreachable();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal(AiFailure.Unavailable, outcome.Failure);
        Assert.Contains("still work", outcome.Message);
        Assert.All(h.Logs(), l => Assert.Equal(AiLogStatus.Unreachable, l.Status));
        Assert.Equal(0, h.QuotaUsed());

        // Unreachable providers are skipped for a minute instead of being hammered.
        await h.Gateway().CompleteAsync(h.Request("q2"), default);
        Assert.Equal(2, h.Clients.Calls.Count);
    }

    [Fact] // GW-09
    public async Task When_everything_is_throttled_the_user_is_told_when_to_retry()
    {
        foreach (var m in h.Db.AiModels) m.RpmLimit = 1;
        h.Save();
        await h.Gateway().CompleteAsync(h.Request("q1"), default);   // takes A's only slot this minute
        await h.Gateway().CompleteAsync(h.Request("q2"), default);   // A is full, so B's only slot

        var outcome = await h.Gateway().CompleteAsync(h.Request("q3"), default);

        Assert.Equal(AiFailure.Busy, outcome.Failure);
        Assert.InRange(outcome.RetryAfterSeconds!.Value, 1, 60);
        Assert.Contains("still works", outcome.Message);
    }

    [Fact] // GW-16: no key, no request
    public async Task A_provider_without_a_key_is_never_called()
    {
        h.Db.AiProviders.Single(p => p.Name == "Provider A").ApiKeySecretRef = "AiKeys:Missing";
        h.Save();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal("Provider B", outcome.Result!.ProviderName);
        Assert.Equal(["model-b"], h.Clients.Calls);
        Assert.False(outcome.Result.WasFallback);   // nothing failed: A simply isn't set up
    }

    [Fact] // GW-18
    public async Task A_chosen_model_that_is_skipped_counts_as_a_fallback()
    {
        h.Runtime.Block(h.ModelB.AiModelId, h.Clock.GetUtcNow().UtcDateTime.AddMinutes(5), "Rate limited");

        var outcome = await h.Gateway().CompleteAsync(h.Request(preferred: h.ModelB.AiModelId), default);

        Assert.Equal("Provider A", outcome.Result!.ProviderName);
        Assert.True(outcome.Result.WasFallback);
        Assert.Equal(["model-a"], h.Clients.Calls);
    }

    [Fact] // GW-17
    public async Task Fixed_model_mode_never_switches()
    {
        var s = h.Db.AiSettings.Single();
        s.RoutingMode = AiRoutingMode.FixedModel;
        s.FixedModelId = h.ModelA.AiModelId;
        h.Save();
        h.Clients.Behaviours["model-a"] = () => throw FakeChatClients.RateLimited();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.NotEqual(AiFailure.None, outcome.Failure);
        Assert.Equal(["model-a"], h.Clients.Calls);
    }

    [Fact] // GW-17
    public async Task Per_feature_mode_uses_the_feature_model_first()
    {
        var s = h.Db.AiSettings.Single();
        s.RoutingMode = AiRoutingMode.PerFeature;
        s.ChatModelId = h.ModelB.AiModelId;
        h.Save();

        var chat = await h.Gateway().CompleteAsync(h.Request("c1", feature: AiFeature.Chat), default);
        var narration = await h.Gateway().CompleteAsync(h.Request("n1", feature: AiFeature.Narration), default);

        Assert.Equal("Provider B", chat.Result!.ProviderName);
        Assert.Equal("Provider A", narration.Result!.ProviderName);
    }

    [Fact] // GW-02 off
    public async Task With_fallback_off_a_failure_is_not_retried_elsewhere()
    {
        h.Db.AiSettings.Single().FallbackOnRateLimit = false;
        h.Save();
        h.Clients.Behaviours["model-a"] = () => throw FakeChatClients.ServerError();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal(AiFailure.Unavailable, outcome.Failure);
        Assert.Equal(["model-a"], h.Clients.Calls);
    }

    [Fact] // AI-11, GW-18
    public async Task A_students_model_choice_goes_first_when_allowed()
    {
        var outcome = await h.Gateway().CompleteAsync(h.Request(preferred: h.ModelB.AiModelId), default);

        Assert.Equal("Provider B", outcome.Result!.ProviderName);
        Assert.False(outcome.Result.WasFallback);
    }

    [Fact] // GW-18
    public async Task A_students_model_choice_is_ignored_when_choosing_is_off()
    {
        h.Db.AiSettings.Single().StudentsMayChooseModel = false;
        h.Save();

        var student = await h.Gateway().CompleteAsync(h.Request("q1", preferred: h.ModelB.AiModelId), default);
        var staff = await h.Gateway().CompleteAsync(h.Request("q2", staff: true, preferred: h.ModelB.AiModelId), default);

        Assert.Equal("Provider A", student.Result!.ProviderName);
        Assert.Equal("Provider B", staff.Result!.ProviderName);
    }

    [Fact] // GW-18: the user is told which model actually answered
    public async Task A_chosen_model_that_is_rate_limited_falls_back_and_says_so()
    {
        h.Clients.Behaviours["model-b"] = () => throw FakeChatClients.RateLimited();

        var outcome = await h.Gateway().CompleteAsync(h.Request(preferred: h.ModelB.AiModelId), default);

        Assert.Equal("Provider A", outcome.Result!.ProviderName);
        Assert.True(outcome.Result.WasFallback);
    }

    [Fact] // GW-11
    public async Task Lab_server_providers_are_skipped_when_turned_off()
    {
        var a = h.Db.AiProviders.Single(p => p.Name == "Provider A");
        a.IsLocal = true;
        h.Db.AiSettings.Single().UseLocalWhenOffline = false;
        h.Save();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal("Provider B", outcome.Result!.ProviderName);
    }

    [Fact] // GW-13
    public async Task Streaming_sends_text_pieces_then_the_result()
    {
        var chunks = new List<AiStreamChunk>();
        await foreach (var c in h.Gateway().StreamAsync(h.Request(feature: AiFeature.Chat), default)) chunks.Add(c);

        Assert.Equal("Answer from A ", string.Concat(chunks.Where(c => c.Delta is not null).Select(c => c.Delta)));
        var final = chunks[^1].Final!;
        Assert.Equal("Answer from A", final.Result!.Text);
        Assert.Equal(AiLogStatus.Ok, h.Logs().Single().Status);
    }

    [Fact] // GW-13 + GW-02: a failure before the first token can still fall back
    public async Task Streaming_falls_back_before_the_first_token()
    {
        h.Clients.Behaviours["model-a"] = () => throw FakeChatClients.RateLimited();

        var chunks = new List<AiStreamChunk>();
        await foreach (var c in h.Gateway().StreamAsync(h.Request(feature: AiFeature.Chat), default)) chunks.Add(c);

        Assert.Equal("Provider B", chunks[^1].Final!.Result!.ProviderName);
        Assert.DoesNotContain(chunks, c => c.Delta?.Contains("from A") == true);
    }

    [Fact] // GW-P1
    public async Task Prompts_carry_no_personal_data()
    {
        await h.Gateway().CompleteAsync(h.Request(), default);

        var prompt = string.Join("\n", h.Clients.Prompts.Single().Select(m => m.Text));
        Assert.Contains("Bubble Sort", prompt);
        Assert.DoesNotContain("Juan", prompt);
        Assert.DoesNotContain("juan@school.test", prompt);
    }

    [Fact] // GW-P5, AI-R6
    public async Task Html_in_answers_is_removed()
    {
        h.Clients.Behaviours["model-a"] = () => "**Swap** <script>alert(1)</script><b>now</b>";

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal("**Swap** now", outcome.Result!.Text);
    }

    [Fact]
    public async Task An_inactive_template_means_the_feature_is_unavailable()
    {
        h.Db.AiPromptTemplates.Single().IsActive = false;
        h.Save();

        var outcome = await h.Gateway().CompleteAsync(h.Request(), default);

        Assert.Equal(AiFailure.Unavailable, outcome.Failure);
        Assert.Empty(h.Clients.Calls);
    }
}
