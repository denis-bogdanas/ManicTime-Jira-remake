using System;
using System.Collections.Generic;
using System.Linq;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>
  /// The changes that make Jira hold the work of ManicTime and nothing else for a range of days. The plugin marks no
  /// worklog as its own: a worklog that equals a piece of work stays, and every other one goes. The only exception are
  /// the worklogs of a task that work names which cannot be saved: the work still exists, so they stay.
  /// </summary>
  /// <param name="Deletions">The worklogs to delete.</param>
  /// <param name="Steps">The work of ManicTime, in the order in which the push saves it.</param>
  public record PushPlan(IReadOnlyList<UserWorklog> Deletions, IReadOnlyList<PushStep> Steps) {
    /// <summary>Compares the work with the worklogs of the range. Each worklog stands for one item at most.</summary>
    /// <param name="work">The work, in the order in which the push saves it.</param>
    /// <param name="worklogs">The worklogs of the user in the range.</param>
    /// <param name="profileTimeZone">The time zone of the Jira profile.</param>
    public static PushPlan Create(
        IReadOnlyList<WorkItem> work, IEnumerable<UserWorklog> worklogs, TimeZoneInfo profileTimeZone) {
      var left = worklogs.ToList();
      var steps = new List<PushStep>();
      foreach (WorkItem item in work) {
        if (item.SkipReason != null) {
          steps.Add(new PushStep(item, null));
          continue;
        }
        var draft = WorklogDraft.Create(item, profileTimeZone);
        int match = left.FindIndex(draft.IsSavedAs);
        if (match < 0) {
          steps.Add(new PushStep(item, draft));
          continue;
        }
        left.RemoveAt(match);
        steps.Add(new PushStep(item with { SkipReason = SkipReason.AlreadySaved }, null));
      }
      HashSet<string> keptTasks = FindUnsavableTasks(work);
      return new PushPlan([.. left.Where(worklog => !keptTasks.Contains(worklog.TaskKey))], steps);
    }

    /// <summary>Returns the keys of the tasks that work names which cannot be saved.</summary>
    public static HashSet<string> FindUnsavableTasks(IEnumerable<WorkItem> work) {
      IEnumerable<string> keys = work.Where(item => item.SkipReason != null).SelectMany(item => item.TaskKeys);
      return keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
  }
}
