using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VISUALLabAI.Domain.Catalog;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Catalog;

/// <summary>
/// Adds catalog rows that are missing (matched by slug). It never overwrites admin edits,
/// except to attach a <see cref="Topic.VisualizerKey"/> to a topic that has none yet, so
/// newly built visualizers light up on existing databases.
/// </summary>
public sealed partial class CatalogSeeder(VisuaLabDbContext db, ILogger<CatalogSeeder> log)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        EnsureUniqueSlugs();

        var subjects = await db.Subjects
            .Include(s => s.Groups).ThenInclude(g => g.Topics).ThenInclude(t => t.Scenarios)
            .ToListAsync(ct);
        var topicsBySlug = subjects.SelectMany(s => s.Groups).SelectMany(g => g.Topics).ToDictionary(t => t.Slug);
        int added = 0, keyed = 0;

        for (var si = 0; si < CatalogSeedData.Subjects.Length; si++)
        {
            var ss = CatalogSeedData.Subjects[si];
            var subject = subjects.FirstOrDefault(s => s.Slug == ss.Slug);
            if (subject is null)
            {
                subject = new Subject
                {
                    Slug = ss.Slug, Name = ss.Name, ShortName = ss.ShortName, Code = ss.Code,
                    Caption = ss.Caption, IconKey = ss.IconKey, SortOrder = si,
                };
                db.Subjects.Add(subject);
                subjects.Add(subject);
            }

            for (var gi = 0; gi < ss.Groups.Length; gi++)
            {
                var gs = ss.Groups[gi];
                var group = subject.Groups.FirstOrDefault(g => g.Name == gs.Name);
                if (group is null)
                {
                    group = new TopicGroup { Name = gs.Name, SortOrder = gi };
                    subject.Groups.Add(group);
                }

                for (var ti = 0; ti < gs.Topics.Length; ti++)
                {
                    var ts = gs.Topics[ti];
                    var slug = ts.Slug ?? Slugify(ts.Title);
                    var topic = topicsBySlug.GetValueOrDefault(slug);
                    if (topic is null)
                    {
                        topic = new Topic
                        {
                            Slug = slug, Title = ts.Title, Summary = ts.Summary, Keywords = ts.Keywords,
                            Priority = ts.Priority, VisualizerKey = ts.VisualizerKey, SortOrder = ti,
                        };
                        group.Topics.Add(topic);
                        topicsBySlug[slug] = topic;
                        added++;
                    }
                    else if (topic.VisualizerKey is null && ts.VisualizerKey is not null)
                    {
                        topic.VisualizerKey = ts.VisualizerKey;
                        topic.Summary ??= ts.Summary;
                        keyed++;
                    }

                    if (ts.DefaultInputJson is not null && !topic.Scenarios.Any(s => s.IsDefault))
                    {
                        topic.Scenarios.Add(new Scenario
                        {
                            Name = "Default", InputJson = ts.DefaultInputJson, IsDefault = true, IsShared = true,
                        });
                    }
                }
            }
        }

        await db.SaveChangesAsync(ct);
        if (added > 0 || keyed > 0)
            log.LogInformation("Catalog seed: {Added} topics added, {Keyed} visualizers attached.", added, keyed);
    }

    private static void EnsureUniqueSlugs()
    {
        var dupes = CatalogSeedData.Subjects
            .SelectMany(s => s.Groups).SelectMany(g => g.Topics)
            .Select(t => t.Slug ?? Slugify(t.Title))
            .GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (dupes.Count > 0)
            throw new InvalidOperationException("Duplicate topic slugs in seed data: " + string.Join(", ", dupes));
    }

    /// <summary>"Dijkstra's Shortest Path" → "dijkstras-shortest-path". Parenthesized text is dropped.</summary>
    public static string Slugify(string title)
    {
        var s = ParenRegex().Replace(title, "");
        s = s.Replace("C#", "csharp").Replace("'", "").Replace("’", "");
        var sb = new StringBuilder();
        foreach (var ch in s.ToLowerInvariant())
            sb.Append(char.IsAsciiLetterOrDigit(ch) ? ch : '-');
        return DashRegex().Replace(sb.ToString(), "-").Trim('-');
    }

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex ParenRegex();

    [GeneratedRegex("-{2,}")]
    private static partial Regex DashRegex();
}
