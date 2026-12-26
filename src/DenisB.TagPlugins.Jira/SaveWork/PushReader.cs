using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>
  /// Reads from Jira what a push needs. A cancel lets the request in flight finish, and the reader sends no further one:
  /// it throws an <see cref="OperationCanceledException"/> instead.
  /// </summary>
  public class PushReader {
    private readonly JiraClient _client;
    private readonly CancellationToken _cancellationToken;

    public PushReader(JiraClient client, CancellationToken cancellationToken) {
      _client = client;
      _cancellationToken = cancellationToken;
    }

    /// <summary>Returns the user of the connection.</summary>
    public Task<JiraUser> ReadUserAsync() => ReadAsync(() => _client.GetMyselfAsync(CancellationToken.None));

    /// <summary>
    /// Asks Jira for the tasks of the work. A task that Jira returns gives its key to the work, and work on any other
    /// task cannot be saved.
    /// </summary>
    public async Task<IReadOnlyList<WorkItem>> LookUpTasksAsync(IReadOnlyList<WorkItem> work) {
      string[] wantedKeys = [.. work.Where(item => item.SkipReason == null).Select(item => item.TaskKey)];
      if (wantedKeys.Length == 0) {
        // Jira refuses a query with an empty list of keys.
        return work;
      }
      IReadOnlyList<JiraIssue> issues = await SearchAsync(PushQuery.FindTasks(wantedKeys)).ConfigureAwait(false);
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

    /// <summary>
    /// Returns the worklogs of the user that start on a day of a range. It leaves out the tasks whose worklogs stay
    /// whatever the push does.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="timeZone">The time zone of the Jira profile, in which the days count.</param>
    /// <param name="work">The work of the range.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    public async Task<IReadOnlyList<UserWorklog>> ReadWorklogsAsync(
        JiraUser user, TimeZoneInfo timeZone, IReadOnlyList<WorkItem> work, DateOnly from, DateOnly to) {
      IReadOnlyList<JiraIssue> issues = await SearchAsync(PushQuery.FindWorklogs(from, to)).ConfigureAwait(false);
      IEnumerable<string> keys = issues.Select(issue => issue.Key)
          .Except(PushPlan.FindUnsavableTasks(work), StringComparer.OrdinalIgnoreCase)
          .Concat(work.Where(item => item.SkipReason == null).Select(item => item.TaskKey));
      var worklogs = new List<UserWorklog>();
      foreach (string key in keys.Distinct(StringComparer.OrdinalIgnoreCase)) {
        IReadOnlyList<JiraWorklog> all = await ReadWorklogsAsync(
            key, ToStart(from, timeZone), ToStart(to.AddDays(1), timeZone)).ConfigureAwait(false);
        worklogs.AddRange(
            from worklog in all
            where worklog.Author?.AccountId == user.AccountId
            let day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(worklog.Started, timeZone).DateTime)
            where day >= @from && day <= to
            select new UserWorklog(key, day, worklog));
      }
      return worklogs;
    }

    private static DateTimeOffset ToStart(DateOnly day, TimeZoneInfo timeZone) {
      var start = day.ToDateTime(TimeOnly.MinValue);
      return new DateTimeOffset(start, timeZone.GetUtcOffset(start));
    }

    /// <summary>Returns the worklogs of all pages of a task.</summary>
    private async Task<IReadOnlyList<JiraWorklog>> ReadWorklogsAsync(
        string taskKey, DateTimeOffset start, DateTimeOffset end) {
      var worklogs = new List<JiraWorklog>();
      while (true) {
        JiraWorklogPage page = await ReadAsync(() => _client.GetWorklogsAsync(
            taskKey, start, end, worklogs.Count, CancellationToken.None)).ConfigureAwait(false);
        worklogs.AddRange(page.Worklogs);
        if (page.Worklogs.Count == 0 || worklogs.Count >= page.Total) {
          return worklogs;
        }
      }
    }

    /// <summary>Returns the issues of all pages of a query.</summary>
    private async Task<IReadOnlyList<JiraIssue>> SearchAsync(string query) {
      var issues = new List<JiraIssue>();
      string? pageToken = null;
      for (int page = 1; page <= SearchCapException.MaxPages; page++) {
        JiraIssuePage answer = await ReadAsync(() => _client.SearchIssuesAsync(
            query, pageToken, CancellationToken.None)).ConfigureAwait(false);
        issues.AddRange(answer.Issues);
        pageToken = answer.NextPageToken;
        if (string.IsNullOrEmpty(pageToken)) {
          return issues;
        }
      }
      throw new SearchCapException();
    }

    private Task<T> ReadAsync<T>(Func<Task<T>> read) {
      _cancellationToken.ThrowIfCancellationRequested();
      return read();
    }
  }
}
