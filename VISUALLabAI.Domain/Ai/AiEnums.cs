namespace VISUALLabAI.Domain.Ai;

/// <summary>What an AI request is for. Models list the roles they serve (AI_MODEL.FeatureRoles).</summary>
[Flags]
public enum AiFeature
{
    None = 0,
    Chat = 1,        // AI-02 Ask About This Step
    Narration = 2,   // AI-01 Explain This Step
    QuizDraft = 4,   // AI-05
    Commands = 8,    // AI-03
    /// <summary>Admin "Test connection". Logged, never a model role.</summary>
    Test = 256,
}

/// <summary>GW-17.</summary>
public enum AiRoutingMode
{
    /// <summary>Providers tried in priority order with fallback.</summary>
    Auto = 0,
    /// <summary>One model for every request, no switching.</summary>
    FixedModel = 1,
    /// <summary>A chosen model per feature, then the Auto order as fallback.</summary>
    PerFeature = 2,
}

/// <summary>Outcome of one attempt or request, as stored in AI_REQUEST_LOG.Status.</summary>
public static class AiLogStatus
{
    public const string Ok = "Ok";
    public const string CacheHit = "CacheHit";
    public const string RateLimited = "RateLimited";
    public const string DailyLimit = "DailyLimit";
    public const string ServerError = "ServerError";
    public const string Unreachable = "Unreachable";
    public const string AuthFailed = "AuthFailed";
    public const string Error = "Error";
}
