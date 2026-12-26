using System.Collections.Generic;
using System.Linq;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>
  /// The changes that make Jira hold the work of ManicTime and nothing else for a range of days. The plugin marks no
  /// worklog as its own: a worklog that equals a piece of work stays, and every other one goes.
  /// </summary>
  /// <param name="Deletions">The worklogs to delete, each with the key of its task.</param>
  /// <param name="Steps">The work of ManicTime, in the order in which the push saves it.</param>
  public record PushPlan(
      IReadOnlyList<(string TaskKey, JiraWorklog Worklog)> Deletions, IReadOnlyList<PushStep> Steps) {
    /// <summary>Compares the work with the worklogs of the range. Each worklog stands for one item at most.</summary>
    public static PushPlan Create(
        IEnumerable<(WorkItem Item, WorklogDraft Worklog)> work,
        IEnumerable<(string TaskKey, JiraWorklog Worklog)> worklogs) {
      var left = worklogs.ToList();
      var steps = new List<PushStep>();
      foreach ((WorkItem item, WorklogDraft draft) in work) {
        int match = left.FindIndex(worklog => draft.Equals(worklog.TaskKey, worklog.Worklog));
        if (match >= 0) {
          left.RemoveAt(match);
        }
        steps.Add(new PushStep(item, draft, IsSaved: match >= 0));
      }
      return new PushPlan(left, steps);
    }
  }
}
