using System.Text.Json;

namespace VISUALLabAI.Application.Catalog;

/// <summary>GET /api/nav/tree (SRS §6.3).</summary>
public sealed record NavTreeDto(IReadOnlyList<NavSubjectDto> Subjects);

public sealed record NavSubjectDto(
    string Slug,
    string Name,
    string? ShortName,
    string? Code,
    string? Caption,
    string IconKey,
    int TopicCount,
    IReadOnlyList<NavGroupDto> Groups);

public sealed record NavGroupDto(int Id, string Name, IReadOnlyList<NavTopicDto> Topics);

/// <param name="IsDraft">Unpublished; only Instructors/Admins receive these (FR-NAV-10).</param>
/// <param name="HasVisualizer">False while the topic's visualizer has not been built yet.</param>
public sealed record NavTopicDto(string Slug, string Title, string? Keywords, bool IsDraft, bool HasVisualizer);

/// <summary>GET /api/topics/{subjectSlug}/{topicSlug}.</summary>
public sealed record TopicDetailDto(
    string SubjectSlug,
    string SubjectName,
    string GroupName,
    string Slug,
    string Title,
    string? Summary,
    string? VisualizerKey,
    bool HasVisualizer,
    string? LessonMarkdown,
    bool IsDraft,
    IReadOnlyList<ScenarioDto> Scenarios);

public sealed record ScenarioDto(int Id, string Name, JsonElement Input, bool IsDefault);
