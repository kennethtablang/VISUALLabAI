using Microsoft.AspNetCore.Identity;

namespace VISUALLabAI.Infrastructure.Identity;

/// <summary>
/// APP_USER (SRS §8.1). Only the minimum personal data is kept (NFR-PRV-02): name, email, student number.
/// None of it is ever sent to an AI provider (GW-P1).
/// </summary>
public class AppUser : IdentityUser<int>
{
    public required string FullName { get; set; }
    public string? StudentNo { get; set; }

    /// <summary>"en" or "fil" (AI-09).</summary>
    public string PreferredLanguage { get; set; } = "en";

    /// <summary>Beginner, Standard or Technical (AI-01).</summary>
    public string ExplanationLevel { get; set; } = "Standard";

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the user accepted the privacy notice at registration (NFR-PRV-01).</summary>
    public DateTime? PrivacyAcceptedAt { get; set; }

    /// <summary>The user's choice in the AI Tutor's model picker; null = Auto (AI-11).</summary>
    public int? PreferredAiModelId { get; set; }

    /// <summary>When the user dismissed the one-time AI usage notice (GW-P3).</summary>
    public DateTime? AiNoticeAcceptedAt { get; set; }
}
