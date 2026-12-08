using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VISUALLabAI.Application.Catalog;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Catalog;

public sealed class CatalogQueries(VisuaLabDbContext db) : ICatalogQueries
{
    public async Task<NavTreeDto> GetNavTreeAsync(bool includeDrafts, CancellationToken ct)
    {
        var subjects = await db.Subjects.AsNoTracking()
            .Where(s => includeDrafts || s.IsPublished)
            .OrderBy(s => s.SortOrder)
            .Select(s => new
            {
                s.Slug, s.Name, s.ShortName, s.Code, s.Caption, s.IconKey, s.IsPublished,
                Groups = s.Groups.OrderBy(g => g.SortOrder).Select(g => new
                {
                    g.TopicGroupId, g.Name,
                    Topics = g.Topics
                        .Where(t => !t.IsArchived && (includeDrafts || t.IsPublished))
                        .OrderBy(t => t.SortOrder)
                        .Select(t => new { t.Slug, t.Title, t.Keywords, t.IsPublished, t.VisualizerKey })
                        .ToList(),
                }).ToList(),
            })
            .ToListAsync(ct);

        return new NavTreeDto(subjects.Select(s =>
        {
            var groups = s.Groups
                .Where(g => g.Topics.Count > 0)
                .Select(g => new NavGroupDto(g.TopicGroupId, g.Name,
                    g.Topics.Select(t => new NavTopicDto(t.Slug, t.Title, t.Keywords,
                        IsDraft: !t.IsPublished || !s.IsPublished,
                        HasVisualizer: t.VisualizerKey != null)).ToList()))
                .ToList();
            return new NavSubjectDto(s.Slug, s.Name, s.ShortName, s.Code, s.Caption, s.IconKey,
                groups.Sum(g => g.Topics.Count), groups);
        }).ToList());
    }

    public async Task<TopicDetailDto?> GetTopicAsync(string subjectSlug, string topicSlug, bool includeDrafts, CancellationToken ct)
    {
        var t = await db.Topics.AsNoTracking()
            .Where(t => t.Slug == topicSlug && t.TopicGroup!.Subject!.Slug == subjectSlug && !t.IsArchived)
            .Where(t => includeDrafts || (t.IsPublished && t.TopicGroup!.Subject!.IsPublished))
            .Select(t => new
            {
                SubjectSlug = t.TopicGroup!.Subject!.Slug,
                SubjectName = t.TopicGroup.Subject.Name,
                SubjectPublished = t.TopicGroup.Subject.IsPublished,
                GroupName = t.TopicGroup.Name,
                t.Slug, t.Title, t.Summary, t.VisualizerKey, t.LessonMarkdown, t.IsPublished,
                Scenarios = t.Scenarios
                    .Where(s => s.IsDefault || s.IsShared)
                    .OrderByDescending(s => s.IsDefault).ThenBy(s => s.Name)
                    .Select(s => new { s.ScenarioId, s.Name, s.InputJson, s.IsDefault })
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

        if (t is null) return null;

        return new TopicDetailDto(t.SubjectSlug, t.SubjectName, t.GroupName, t.Slug, t.Title, t.Summary,
            t.VisualizerKey, t.VisualizerKey != null, t.LessonMarkdown,
            IsDraft: !t.IsPublished || !t.SubjectPublished,
            t.Scenarios.Select(s => new ScenarioDto(s.ScenarioId, s.Name,
                JsonSerializer.Deserialize<JsonElement>(s.InputJson), s.IsDefault)).ToList());
    }

    public Task<TopicRefDto?> GetTopicByVisualizerKeyAsync(string visualizerKey, CancellationToken ct) =>
        db.Topics.AsNoTracking()
            .Where(t => t.VisualizerKey == visualizerKey && !t.IsArchived)
            .OrderByDescending(t => t.IsPublished)
            .Select(t => new TopicRefDto(t.Title, t.TopicGroup!.Subject!.Name))
            .FirstOrDefaultAsync(ct);
}
