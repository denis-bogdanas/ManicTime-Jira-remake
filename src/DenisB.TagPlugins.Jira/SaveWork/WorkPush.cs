using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.Settings;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Saves the tag entries of a range of days as worklogs in Jira.</summary>
  public class WorkPush {
    private readonly ITagTimeline _timeline;
    private readonly JiraConnections _connections;
    private readonly JiraClientFactory _clientFactory;

    public WorkPush(ITagTimeline timeline, JiraConnections connections, JiraClientFactory clientFactory) {
      _timeline = timeline;
      _connections = connections;
      _clientFactory = clientFactory;
    }

    /// <summary>Pushes the days from <paramref name="from"/> to <paramref name="to"/>.</summary>
    /// <param name="connectionId">The connection to push to.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="cancellationToken">Stops the push.</param>
    public async Task<PushReport> PushAsync(
        int connectionId, DateOnly from, DateOnly to, CancellationToken cancellationToken) {
      JiraConnection connection = _connections.Get(connectionId);
      JiraClient client = _clientFactory.Create(connectionId);
      IReadOnlyList<TagEntry> entries = await _timeline
          .GetEntriesAsync(ToStart(from), ToStart(to.AddDays(1)), cancellationToken).ConfigureAwait(false);
      IReadOnlyList<WorkItem> items = WorkSelection.Order(
          WorkSelection.Select(entries, connection.StartingTags, from, to),
          connection.Settings.ProjectModelItems ?? []);
      if (items.Count > 0) {
        // Jira refuses a query with an empty list of keys.
        string query = PushQuery.FindTasks(items.Select(item => item.TaskKey), connection.Settings);
        await SearchAsync(client, query, cancellationToken).ConfigureAwait(false);
      }
      return new PushReport(items.Count > 0);
    }

    private static DateTime ToStart(DateOnly day) => day.ToDateTime(TimeOnly.MinValue);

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
  }
}
