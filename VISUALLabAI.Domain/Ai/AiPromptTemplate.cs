namespace VISUALLabAI.Domain.Ai;

/// <summary>AI_PROMPT_TEMPLATE: versioned; exactly one active version per key (FR-ADM-05).</summary>
public class AiPromptTemplate
{
    public int AiPromptTemplateId { get; set; }
    public required string TemplateKey { get; set; }
    public int Version { get; set; } = 1;
    public required string SystemPrompt { get; set; }
    public required string UserPromptTemplate { get; set; }
    public string? OutputSchemaJson { get; set; }

    /// <summary>max_tokens for this template (GW-12); capped by the model's limit.</summary>
    public int MaxTokens { get; set; } = 300;

    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
