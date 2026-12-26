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
    private readonly ILogger<WorkPush> _logger;

    public WorkPush(
        ITagTimeline timeline,
        JiraConnections connections,
        JiraClientFactory clientFactory,
        ILogger<WorkPush> logger) {
      _timeline = timeline;
      _connections = connections;
      _clientFactory = clientFactory;
      _logger = logger;
    }

    /// <summary>
    /// Pushes the days from <paramref name="from"/> to <paramref name="to"/>. Throws when a read fails. A write that
    /// fails marks its row, and the other writes go on.
    /// </summary>
    /// <param name="connectionId">The connection to push to.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="cancellationToken">Stops the push.</param>
    public async Task<PushReport> PushAsync(
        int connectionId, DateOnly from, DateOnly to, CancellationToken cancellationToken) {
      JiraClient client = _clientFactory.Create(connectionId);
      PushPlan plan = await PlanAsync(client, _connections.Get(connectionId), from, to, cancellationToken)
          .ConfigureAwait(false);

      var rows = new List<PushRow>();
      foreach (UserWorklog worklog in plan.Deletions) {
        Report(await DeleteAsync(client, worklog, cancellationToken).ConfigureAwait(false));
      }
      foreach (PushStep step in plan.Steps) {
        Report(await SaveAsync(client, step, cancellationToken).ConfigureAwait(false));
      }
      return new PushReport(plan.Steps.Count > 0, rows);

      void Report(PushRow row) {
        rows.Add(row);
        if (row.Error != null) {
          _logger.LogError(
              row.Error,
              "{Action} of the worklog of {TaskKey} on {Day:yyyy-MM-dd} failed.",
              row.Action,
              row.TaskKey,
              row.Day);
        }
      }
    }

    private static DateTime ToStart(DateOnly day) => day.ToDateTime(TimeOnly.MinValue);

    private static DateTimeOffset ToStart(DateOnly day, TimeZoneInfo timeZone) {
      DateTime start = ToStart(day);
      return new DateTimeOffset(start, timeZone.GetUtcOffset(start));
    }

    private static async Task<PushRow> DeleteAsync(
        JiraClient client, UserWorklog saved, CancellationToken cancellationToken) {
      JiraWorklog worklog = saved.Worklog;
      Exception? error = await TryAsync(() => client.DeleteWorklogAsync(saved.TaskKey, worklog.Id, cancellationToken))
          .ConfigureAwait(false);
      var duration = TimeSpan.FromSeconds(worklog.TimeSpentSeconds);
      return new PushRow(saved.Day, saved.TaskKey, duration, worklog.Comment, PushAction.Delete) { Error = error };
    }

    private static async Task<PushRow> SaveAsync(
        JiraClient client, PushStep step, CancellationToken cancellationToken) {
      WorkItem item = step.Item;
      var row = new PushRow(
          DateOnly.FromDateTime(item.Start), item.TaskKey, item.Duration, item.Note, PushAction.Skip);
      if (step.Worklog is not WorklogDraft worklog) {
        return row with { SkipReason = item.SkipReason };
      }
      Exception? error = await TryAsync(() => client.AddWorklogAsync(
          worklog.TaskKey, worklog.Started, worklog.Seconds, worklog.Comment, cancellationToken)).ConfigureAwait(false);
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

    /// <summary>
    /// Asks Jira for the tasks of the work. A task that Jira returns gives its key to the work, and work on any other
    /// task cannot be saved.
    /// </summary>
    private static async Task<IReadOnlyList<WorkItem>> LookUpTasksAsync(
        JiraClient client, IReadOnlyList<WorkItem> work, CancellationToken cancellationToken) {
      string[] wantedKeys = [.. work.Where(item => item.SkipReason == null).Select(item => item.TaskKey)];
      if (wantedKeys.Length == 0) {
        // Jira refuses a query with an empty list of keys.
        return work;
      }
      string query = PushQuery.FindTasks(wantedKeys);
      IReadOnlyList<JiraIssue> issues = await SearchAsync(client, query, cancellationToken).ConfigureAwait(false);
      ILookup<string, string> keys = issues.ToLookup(
          issue => issue.Key, issue => issue.Key, StringComparer.OrdinalIgnoreCase);
      return [
        .. from item in work
           let key = keys[item.TaskKey].FirstOrDefault()
           select item.SkipReason != null ? item
               : key != null ? item with { TaskKeys = [key] }
               : item with { SkipReason = SkipReason.TaskNotReturned },
      ];
    }

    /// <summary>Returns the worklogs of the user that start on a day of the range.</summary>
    private static async Task<IReadOnlyList<UserWorklog>> ReadWorklogsAsync(
        JiraClient client,
        string accountId,
        TimeZoneInfo profileTimeZone,
        IReadOnlyList<WorkItem> work,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken) {
      IReadOnlyList<JiraIssue> issues = await SearchAsync(client, PushQuery.FindWorklogs(from, to), cancellationToken)
          .ConfigureAwait(false);
      DateTimeOffset start = ToStart(from, profileTimeZone);
      DateTimeOffset end = ToStart(to.AddDays(1), profileTimeZone);
      var worklogs = new List<UserWorklog>();
      IEnumerable<string> keys = issues.Select(issue => issue.Key)
          .Except(PushPlan.FindUnsavableTasks(work), StringComparer.OrdinalIgnoreCase)
          .Concat(work.Where(item => item.SkipReason == null).Select(item => item.TaskKey));
      foreach (string key in keys.Distinct(StringComparer.OrdinalIgnoreCase)) {
        IReadOnlyList<JiraWorklog> all = await client.GetWorklogsAsync(key, start, end, cancellationToken)
            .ConfigureAwait(false);
        worklogs.AddRange(
            from worklog in all
            where worklog.Author?.AccountId == accountId
            let day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(worklog.Started, profileTimeZone).DateTime)
            where day >= @from && day <= to
            select new UserWorklog(key, day, worklog));
      }
      return worklogs;
    }

    /// <summary>Returns the issues of all pages of a query.</summary>
    private static async Task<IReadOnlyList<JiraIssue>> SearchAsync(
        JiraClient client, string query, CancellationToken cancellationToken) {
      var issues = new List<JiraIssue>();
      string? pageToken = null;
      for (int page = 1; page <= SearchCapException.MaxPages; page++) {
        JiraIssuePage answer = await client.SearchIssuesAsync(query, pageToken, cancellationToken)
            .ConfigureAwait(false);
        issues.AddRange(answer.Issues);
        pageToken = answer.NextPageToken;
        if (string.IsNullOrEmpty(pageToken)) {
          return issues;
        }
      }
      throw new SearchCapException();
    }

    /// <summary>Reads all that a push needs and compares the two sides.</summary>
    private async Task<PushPlan> PlanAsync(
        JiraClient client, JiraConnection connection, DateOnly from, DateOnly to, CancellationToken cancellationToken) {
      IReadOnlyList<TagEntry> entries = await _timeline
          .GetEntriesAsync(ToStart(from), ToStart(to.AddDays(1)), cancellationToken).ConfigureAwait(false);
      IReadOnlyList<WorkItem> items = WorkSelection.Order(
          WorkSelection.Select(entries, connection.StartingTags, from, to),
          connection.Settings.ProjectModelItems ?? []);

      JiraUser user = await client.GetMyselfAsync(cancellationToken).ConfigureAwait(false);
      TimeZoneInfo timeZone = user.TimeZone == null
          ? TimeZoneInfo.Local
          : TimeZoneInfo.FindSystemTimeZoneById(user.TimeZone);
      items = await LookUpTasksAsync(client, items, cancellationToken).ConfigureAwait(false);
      IReadOnlyList<UserWorklog> worklogs = await ReadWorklogsAsync(
          client, user.AccountId, timeZone, items, from, to, cancellationToken).ConfigureAwait(false);
      return PushPlan.Create(items, worklogs, timeZone);
    }
  }
}
