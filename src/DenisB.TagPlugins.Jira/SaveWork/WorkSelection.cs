using System;
using System.Collections.Generic;
using System.Linq;
using DenisB.TagPlugins.Jira.Settings;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Turns the tag entries of a range of days into the work that a push saves.</summary>
  public static class WorkSelection {
    /// <summary>Returns one item per day and tag entry, for the entries that name a task.</summary>
    /// <param name="entries">The tag entries.</param>
    /// <param name="startingTags">The tags that an entry must carry.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    public static IReadOnlyList<WorkItem> Select(
        IEnumerable<TagEntry> entries, IReadOnlyList<string> startingTags, DateOnly from, DateOnly to) {
      return [
        .. from entry in entries
           where startingTags.All(tag => entry.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
           let keys = TaskTag.FindKeys(entry.Tags)
           where keys.Count > 0
           from part in SplitByDay(entry)
           where DateOnly.FromDateTime(part.Start) >= @from && DateOnly.FromDateTime(part.Start) <= to
           select new WorkItem(part.Start, part.End - part.Start, keys, entry.Note, entry.Tags) {
             SkipReason = keys.Count > 1 ? SkipReason.SeveralTasks : null,
           },
      ];
    }

    /// <summary>
    /// Puts the items into the order in which a push saves them: day by day, and within a day the items of each project
    /// of the connection in the order of the projects, and then all others.
    /// </summary>
    public static IReadOnlyList<WorkItem> Order(IEnumerable<WorkItem> items, IReadOnlyList<ProjectItem> projects) {
      return [
        .. items.OrderBy(item => item.Start.Date).ThenBy(item => {
          int project = projects.ToList().FindIndex(project => item.Tags.Contains(project.ProjectName));
          return project < 0 ? projects.Count : project;
        }),
      ];
    }

    private static IEnumerable<TagEntry> SplitByDay(TagEntry entry) {
      DateTime start = entry.Start;
      while (start.Date < entry.End.Date) {
        yield return entry with { Start = start, End = start.Date.AddDays(1) };
        start = start.Date.AddDays(1);
      }
      yield return entry with { Start = start };
    }
  }
}
