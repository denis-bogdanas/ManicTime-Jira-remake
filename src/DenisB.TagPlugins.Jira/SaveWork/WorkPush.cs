using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.Settings;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>
  /// Saves the tag entries of a range of days as worklogs in Jira. After a push, Jira holds for the range exactly the
  /// worklogs that the tag entries stand for. A push finishes all its reads before its first write, so an error of a
  /// read leaves Jira as it is.
  /// </summary>
  public class WorkPush {
    private readonly ITagTimeline _timeline;
    private readonly JiraConnections _connections;
    private readonly JiraClientFactory _clientFactory;
    private readonly ActivityLog _activityLog;
    private readonly ILogger<WorkPush> _logger;

    public WorkPush(
        ITagTimeline timeline,
        JiraConnections connections,
        JiraClientFactory clientFactory,
        ActivityLog activityLog,
        ILogger<WorkPush> logger) {
      _timeline = timeline;
      _connections = connections;
      _clientFactory = clientFactory;
      _activityLog = activityLog;
      _logger = logger;
    }

    /// <summary>
    /// Pushes the days from <paramref name="from"/> to <paramref name="to"/>. Throws when a read fails. A write that
    /// fails marks its row, and the other writes go on.
    /// </summary>
    /// <param name="connectionId">The connection to push to.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="cancellationToken">
    /// Stops the push. The request in flight still finishes. A push that had not reached its writes throws an
    /// <see cref="OperationCanceledException"/>. A later one reports what it did.
    /// </param>
    public async Task<PushReport> PushAsync(
        int connectionId, DateOnly from, DateOnly to, CancellationToken cancellationToken) {
      JiraClient client = _clientFactory.Create(connectionId);
      PushPlan plan = await PlanAsync(client, _connections.Get(connectionId), from, to, cancellationToken)
          .ConfigureAwait(false);
      // No day is complete before the last deletion.
      IEnumerable<(DateOnly Day, Func<Task<PushRow>> RunAsync)> actions = [
        .. plan.Deletions.Select(worklog => (from, (Func<Task<PushRow>>)(() => DeleteAsync(client, worklog)))),
        .. plan.Steps.Select(step => (
            DateOnly.FromDateTime(step.Item.Start), (Func<Task<PushRow>>)(() => SaveAsync(client, step)))),
      ];
      var rows = new List<PushRow>();
      var report = new PushReport(plan.Steps.Count > 0, rows);
      foreach ((DateOnly day, Func<Task<PushRow>> runAsync) in actions) {
        if (cancellationToken.IsCancellationRequested) {
          return rows.Count > 0
              ? report with { FirstUnfinishedDay = day }
              : throw new OperationCanceledException(cancellationToken);
        }
        PushRow row = await runAsync().ConfigureAwait(false);
        rows.Add(row);
        _activityLog.WriteDecision(row);
        if (row.Error != null) {
          _logger.LogError(
              row.Error,
              "{Action} of the worklog of {TaskKey} on {Day:yyyy-MM-dd} failed.",
              row.Action,
              row.TaskKey,
              row.Day);
        }
      }
      return report;
    }

    private static async Task<PushRow> DeleteAsync(JiraClient client, UserWorklog saved) {
      JiraWorklog worklog = saved.Worklog;
      Exception? error = await TryAsync(
          () => client.DeleteWorklogAsync(saved.TaskKey, worklog.Id, CancellationToken.None)).ConfigureAwait(false);
      var duration = TimeSpan.FromSeconds(worklog.TimeSpentSeconds);
      return new PushRow(saved.Day, saved.TaskKey, duration, worklog.Comment, PushAction.Delete) { Error = error };
    }

    private static async Task<PushRow> SaveAsync(JiraClient client, PushStep step) {
      WorkItem item = step.Item;
      var row = new PushRow(
          DateOnly.FromDateTime(item.Start), item.TaskKey, item.Duration, item.Note, PushAction.Skip);
      if (step.Worklog is not WorklogDraft worklog) {
        return row with { SkipReason = item.SkipReason };
      }
      Exception? error = await TryAsync(() => client.AddWorklogAsync(
          worklog.TaskKey, worklog.Started, worklog.Seconds, worklog.Comment, CancellationToken.None))
          .ConfigureAwait(false);
      return row with { Action = PushAction.Add, Error = error };
    }

    /// <summary>Runs a write and returns its error, or null when it succeeded.</summary>
    private static async Task<Exception?> TryAsync(Func<Task> write) {
      try {
        await write().ConfigureAwait(false);
        return null;
      } catch (Exception error) {
        return error;
      }
    }

    /// <summary>Reads all that a push needs and compares the two sides.</summary>
    private async Task<PushPlan> PlanAsync(
        JiraClient client, JiraConnection connection, DateOnly from, DateOnly to, CancellationToken cancellationToken) {
      IReadOnlyList<TagEntry> entries = await _timeline.GetEntriesAsync(
          from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue), cancellationToken)
          .ConfigureAwait(false);
      IReadOnlyList<WorkItem> work = WorkSelection.Order(
          WorkSelection.Select(entries, connection.StartingTags, from, to),
          connection.Settings.ProjectModelItems ?? []);

      var reader = new PushReader(client, cancellationToken);
      JiraUser user = await reader.ReadUserAsync().ConfigureAwait(false);
      TimeZoneInfo timeZone = user.TimeZone == null
          ? TimeZoneInfo.Local
          : TimeZoneInfo.FindSystemTimeZoneById(user.TimeZone);
      work = await reader.LookUpTasksAsync(work).ConfigureAwait(false);
      IReadOnlyList<UserWorklog> worklogs = await reader.ReadWorklogsAsync(user, timeZone, work, from, to)
          .ConfigureAwait(false);
      return PushPlan.Create(work, worklogs, timeZone);
    }
  }
}
