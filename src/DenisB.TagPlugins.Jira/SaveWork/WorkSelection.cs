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
           where part.Start < part.End
           where DateOnly.FromDateTime(part.Start) >= @from && DateOnly.FromDateTime(part.Start) <= to
           select new WorkItem(part.Start, part.End - part.Start, keys, entry.Note, entry.Tags) {
             SkipReason = keys.Count > 1 ? SkipReason.SeveralTasks : null,
           },
      ];
    }

    /// <summary>
    /// Puts the items into the order in which a push saves them: day by day, and within a day project by project. The
    /// key of the task tells the project.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="projects">
    /// The projects of the connection. Their items come in the order of the projects, and all others follow. The list is
    /// empty when the user chose all projects. The items then come in the order of the project keys.
    /// </param>
    public static IReadOnlyList<WorkItem> Order(IEnumerable<WorkItem> items, IReadOnlyList<ProjectItem> projects) {
      string[] keys = [.. projects.Select(project => project.Key.ToUpperInvariant())];
      return [
        .. items.OrderBy(item => item.Start.Date)
            .ThenBy(item => FindProject(item) is not string project ? int.MaxValue
                : keys.Length == 0 ? 0
                : Array.IndexOf(keys, project) is >= 0 and int index ? index
                : int.MaxValue)
            .ThenBy(item => keys.Length == 0 ? FindProject(item) : null, StringComparer.Ordinal),
      ];
    }

    /// <summary>Returns the key of the project in upper case, or null when the item names more than one task.</summary>
    private static string? FindProject(WorkItem item) {
      return item.TaskKeys.Count == 1 ? item.TaskKey[..item.TaskKey.LastIndexOf('-')].ToUpperInvariant() : null;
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
