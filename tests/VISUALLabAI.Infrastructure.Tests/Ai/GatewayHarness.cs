using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Domain.Ai;
using VISUALLabAI.Infrastructure.Ai;
using VISUALLabAI.Infrastructure.Identity;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Tests.Ai;

/// <summary>Fake providers: each model key answers with a scripted behaviour and every call is recorded.</summary>
public sealed class FakeChatClients : IChatClientFactory
{
    public Dictionary<string, Func<string>> Behaviours { get; } = [];
    public List<string> Calls { get; } = [];
    public List<List<ChatMessage>> Prompts { get; } = [];

    public IChatClient Create(AiProvider provider, AiModel model, string? apiKey) => new Client(this, model.ModelKey);

    public static Exception RateLimited(string message = "Rate limit reached: requests per minute (RPM)") =>
        new HttpRequestException(message, null, HttpStatusCode.TooManyRequests);

    public static Exception DailyLimit() =>
        new HttpRequestException("Rate limit reached for model on requests per day (RPD): Limit 1000", null, HttpStatusCode.TooManyRequests);

    public static Exception Unreachable() => new HttpRequestException("No connection could be made.");

    public static Exception ServerError() => new HttpRequestException("Bad gateway", null, HttpStatusCode.BadGateway);

    private sealed class Client(FakeChatClients owner, string model) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken ct = default)
        {
            owner.Calls.Add(model);
            owner.Prompts.Add(messages.ToList());
            var text = owner.Behaviours[model]();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
            {
                Usage = new UsageDetails { InputTokenCount = 40, OutputTokenCount = 12 },
            });
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, [EnumeratorCancellation] CancellationToken ct = default)
        {
            owner.Calls.Add(model);
            owner.Prompts.Add(messages.ToList());
            var text = owner.Behaviours[model]();   // a failure here happens before the first token
            foreach (var word in text.Split(' '))
            {
                await Task.Yield();
                yield return new ChatResponseUpdate(ChatRole.Assistant, word + " ");
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}

/// <summary>
/// A gateway over an in-memory SQLite database with two internet providers, A (priority 1) and B (priority 2),
/// one model each, both with keys configured.
/// </summary>
public sealed class GatewayHarness : IDisposable
{
    private readonly SqliteConnection _connection;

    public VisuaLabDbContext Db { get; }
    public AiRuntimeState Runtime { get; } = new();
    public FakeChatClients Clients { get; } = new();
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 8, 2, 0, 0, TimeSpan.Zero));
    public AiKeyResolver Keys { get; }
    public int StudentId { get; }
    public AiModel ModelA { get; }
    public AiModel ModelB { get; }
    public AiSettings Settings { get; }

    public GatewayHarness()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        Db = new VisuaLabDbContext(new DbContextOptionsBuilder<VisuaLabDbContext>().UseSqlite(_connection).Options);
        Db.Database.EnsureCreated();

        Keys = new AiKeyResolver(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AiKeys:A"] = "key-a", ["AiKeys:B"] = "key-b" })
            .Build());

        var student = new AppUser { FullName = "Juan Dela Cruz", UserName = "juan@school.test", Email = "juan@school.test" };
        Db.Users.Add(student);

        Settings = new AiSettings { PseudonymSalt = "salt", DailyStudentLimit = 30, MaxQueueWaitSeconds = 0 };
        Db.AiSettings.Add(Settings);

        Db.AiPromptTemplates.Add(new AiPromptTemplate
        {
            TemplateKey = "explain-step", Version = 1, IsActive = true, MaxTokens = 200,
            SystemPrompt = "You explain {{topicTitle}}.", UserPromptTemplate = "STEP {{stepIndex}} <STATE>{{state}}</STATE>",
        });

        ModelA = new AiModel { ModelKey = "model-a", DisplayName = "A1", FeatureRoles = AiFeature.Chat | AiFeature.Narration, RpmLimit = 100, RpdLimit = 1000 };
        ModelB = new AiModel { ModelKey = "model-b", DisplayName = "B1", FeatureRoles = AiFeature.Chat | AiFeature.Narration, RpmLimit = 100, RpdLimit = 1000 };
        Db.AiProviders.Add(new AiProvider { Name = "Provider A", BaseUrl = "https://a.test/v1", ApiKeySecretRef = "AiKeys:A", Priority = 1, Models = [ModelA] });
        Db.AiProviders.Add(new AiProvider { Name = "Provider B", BaseUrl = "https://b.test/v1", ApiKeySecretRef = "AiKeys:B", Priority = 2, Models = [ModelB] });
        Db.SaveChanges();
        StudentId = student.Id;

        Clients.Behaviours["model-a"] = () => "Answer from A";
        Clients.Behaviours["model-b"] = () => "Answer from B";
    }

    public AiGateway Gateway() =>
        new(Db, Runtime, new AiUsage(Db, Runtime, Keys), Clients, Keys, Clock, NullLogger<AiGateway>.Instance);

    public AiRequest Request(string question = "bubble|abc|4", bool staff = false, int? preferred = null,
        AiFeature feature = AiFeature.Narration) => new()
    {
        Feature = feature,
        TemplateKey = "explain-step",
        Variables = new Dictionary<string, string> { ["topicTitle"] = "Bubble Sort", ["stepIndex"] = "5", ["state"] = "{\"array\":[2,5]}" },
        CacheDiscriminator = question,
        TopicKey = "dsa.sorting.bubble",
        UserId = StudentId,
        QuotaExempt = staff,
        PreferredModelId = preferred,
    };

    /// <summary>Persist edits made to tracked settings/models, then forget tracked state like a new request would.</summary>
    public void Save()
    {
        Db.SaveChanges();
        Db.ChangeTracker.Clear();
    }

    public int QuotaUsed() => Db.AiUserQuotas.AsNoTracking().Where(q => q.UserId == StudentId).Sum(q => q.RequestsUsed);

    public List<AiRequestLog> Logs() => Db.AiRequestLogs.AsNoTracking().OrderBy(l => l.AiRequestLogId).ToList();

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
