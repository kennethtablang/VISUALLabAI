namespace VISUALLabAI.Application.Catalog;

/// <summary>Read side of the topic catalog. Implemented in Infrastructure over EF Core.</summary>
public interface ICatalogQueries
{
    /// <param name="includeDrafts">True for Instructors and Administrators (FR-NAV-10).</param>
    Task<NavTreeDto> GetNavTreeAsync(bool includeDrafts, CancellationToken ct);

    Task<TopicDetailDto?> GetTopicAsync(string subjectSlug, string topicSlug, bool includeDrafts, CancellationToken ct);

    /// <summary>Title and subject of the (non-archived) topic that uses a visualizer, for AI prompts.</summary>
    Task<TopicRefDto?> GetTopicByVisualizerKeyAsync(string visualizerKey, CancellationToken ct);
}

public sealed record TopicRefDto(string Title, string SubjectName);
