namespace VISUALLabAI.Domain.Ai;

/// <summary>Single-row gateway settings edited on Settings → AI Providers (FR-ADM-04). All runtime-configurable (C-03).</summary>
public class AiSettings
{
    public int AiSettingsId { get; set; }

    public AiRoutingMode RoutingMode { get; set; } = AiRoutingMode.Auto;

    /// <summary>Used when <see cref="RoutingMode"/> is FixedModel.</summary>
    public int? FixedModelId { get; set; }

    // Per-feature routing (GW-17).
    public int? ChatModelId { get; set; }
    public int? NarrationModelId { get; set; }
    public int? CommandsModelId { get; set; }
    public int? QuizDraftModelId { get; set; }

    /// <summary>On a 429 or error, try the next provider (GW-02).</summary>
    public bool FallbackOnRateLimit { get; set; } = true;

    /// <summary>Serve a cached answer before calling any provider (GW-05).</summary>
    public bool UseCacheFirst { get; set; } = true;

    /// <summary>Include lab-server providers (GW-11).</summary>
    public bool UseLocalWhenOffline { get; set; } = true;

    /// <summary>Show the model picker to students (GW-18 / AI-11).</summary>
    public bool StudentsMayChooseModel { get; set; } = true;

    /// <summary>Requests per student per day; cached answers don't count (GW-07).</summary>
    public int DailyStudentLimit { get; set; } = 30;

    /// <summary>How long a request may wait for a rate-limited provider before "AI is busy" (GW-09).</summary>
    public int MaxQueueWaitSeconds { get; set; } = 15;

    /// <summary>IANA zone that defines a student's "day" for quotas and the dashboard.</summary>
    public string QuotaTimeZone { get; set; } = "Asia/Manila";

    /// <summary>Random per-installation salt for pseudonymous user ids in logs (GW-15, GW-P1).</summary>
    public string PseudonymSalt { get; set; } = "";
}
