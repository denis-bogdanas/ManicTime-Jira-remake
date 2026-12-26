using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.OAuth;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The Jira REST calls of the plugin, for one connection.</summary>
  public class JiraClient {
    /// <summary>The path of the search for issues.</summary>
    public const string SearchPath = "/rest/api/3/search/jql";

    /// <summary>The number of issues that the plugin asks for. Jira Cloud returns fewer.</summary>
    private const int _maxIssuesPerPage = 1000;

    private const string _browseProjects = "BROWSE_PROJECTS";

    private readonly ILogger<JiraClient> _logger;
    private readonly JiraRequestSender _sender;
    private readonly ICredentialSource _credentials;

    public JiraClient(
        JiraRequestSender sender, ICredentialSource credentials, ILogger<JiraClient> logger) {
      _logger = logger;
      _sender = sender;
      _credentials = credentials;
    }

    /// <summary>Returns the user of the connection.</summary>
    public Task<JiraUser> GetMyselfAsync(CancellationToken cancellationToken) {
      return GetAsync<JiraUser>("/rest/api/2/myself", cancellationToken);
    }

    /// <summary>Returns the projects of the site.</summary>
    public async Task<IReadOnlyList<JiraProject>> GetProjectsAsync(CancellationToken cancellationToken) {
      return await GetAsync<JiraProject[]>("/rest/api/2/project", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Returns the issue statuses of the site.</summary>
    public async Task<IReadOnlyList<JiraStatus>> GetStatusesAsync(CancellationToken cancellationToken) {
      return await GetAsync<JiraStatus[]>("/rest/api/2/status", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Tells whether the user may browse a project. A check that Jira refuses counts as a missing permission.
    /// </summary>
    public async Task<bool> CanBrowseAsync(string projectKey, CancellationToken cancellationToken) {
      string path = $"/rest/api/2/mypermissions?projectKey={Uri.EscapeDataString(projectKey)}"
          + $"&permissions={_browseProjects}";
      try {
        JiraPermissions answer = await GetAsync<JiraPermissions>(path, cancellationToken).ConfigureAwait(false);
        return answer.Permissions.TryGetValue(_browseProjects, out JiraPermission? permission)
            && permission.HavePermission;
      } catch (JiraApiException error) {
        _logger.LogError(error, "The check of the permission to browse the project {Project} failed.", projectKey);
        return false;
      }
    }

    /// <summary>Returns the number of issues that a query finds.</summary>
    public async Task<int> CountIssuesAsync(string query, CancellationToken cancellationToken) {
      JiraIssueCount answer = await PostAsync<JiraIssueCount>(
          "/rest/api/3/search/approximate-count", new { Jql = query }, cancellationToken).ConfigureAwait(false);
      return answer.Count;
    }

    /// <summary>Returns one page of the issues that a query finds, with their summaries and projects.</summary>
    /// <param name="query">The JQL query.</param>
    /// <param name="pageToken">The token that the page before it gave, or null for the first page.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task<JiraIssuePage> SearchIssuesAsync(
        string query, string? pageToken, CancellationToken cancellationToken) {
      var body = new {
        MaxResults = _maxIssuesPerPage,
        Jql = query,
        Fields = (string[])["summary", "project"],
        NextPageToken = pageToken,
      };
      return PostAsync<JiraIssuePage>(SearchPath, body, cancellationToken);
    }

    /// <summary>
    /// Returns the worklogs of an issue that start in a period. An issue that does not exist has none.
    /// </summary>
    /// <param name="issueKey">The key of the issue.</param>
    /// <param name="start">The first moment of the period.</param>
    /// <param name="end">The first moment after the period.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<IReadOnlyList<JiraWorklog>> GetWorklogsAsync(
        string issueKey, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken) {
      // Jira leaves out a worklog that starts exactly at one of the two limits.
      string path = GetWorklogPath(issueKey)
          + $"?startedAfter={start.ToUnixTimeMilliseconds() - 1}&startedBefore={end.ToUnixTimeMilliseconds()}";
      var worklogs = new List<JiraWorklog>();
      try {
        while (true) {
          string pagePath = worklogs.Count == 0 ? path : $"{path}&startAt={worklogs.Count}";
          JiraWorklogPage page = await GetAsync<JiraWorklogPage>(pagePath, cancellationToken).ConfigureAwait(false);
          worklogs.AddRange(page.Worklogs);
          if (page.Worklogs.Count == 0 || worklogs.Count >= page.Total) {
            return worklogs;
          }
        }
      } catch (JiraApiException error) when (error.StatusCode == HttpStatusCode.NotFound) {
        return [];
      }
    }

    /// <summary>Creates a worklog of the user.</summary>
    /// <param name="issueKey">The key of the issue.</param>
    /// <param name="started">The start.</param>
    /// <param name="seconds">The duration. Jira cuts it to whole minutes and refuses less than one.</param>
    /// <param name="comment">The comment, or null.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task AddWorklogAsync(
        string issueKey, DateTimeOffset started, int seconds, string? comment, CancellationToken cancellationToken) {
      var body = new {
        TimeSpentSeconds = seconds * 1.0m,
        Started = JiraTimeConverter.Format(started),
        Comment = comment,
      };
      _logger.LogInformation(
          "AddWorklog{Worklog}",
          JsonText.Write(new { Issue = issueKey, Worklog = body, IsTempoEnabled = false, IsCloud = true }));
      return _sender.SendAsync(_credentials, HttpMethod.Post, GetWorklogPath(issueKey), body, cancellationToken);
    }

    /// <summary>Deletes a worklog. A worklog that does not exist any more raises no error.</summary>
    public async Task DeleteWorklogAsync(string issueKey, string worklogId, CancellationToken cancellationToken) {
      string path = $"{GetWorklogPath(issueKey)}/{worklogId}";
      try {
        await _sender.SendAsync(_credentials, HttpMethod.Delete, path, body: null, cancellationToken)
            .ConfigureAwait(false);
      } catch (JiraApiException error) when (error.StatusCode == HttpStatusCode.NotFound) {
        // The worklog is gone, which is what the caller wants.
      }
    }

    private static string GetWorklogPath(string issueKey) {
      return $"/rest/api/2/issue/{Uri.EscapeDataString(issueKey)}/worklog";
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken) {
      string answer = await _sender.SendAsync(_credentials, HttpMethod.Get, path, body: null, cancellationToken)
          .ConfigureAwait(false);
      return JsonText.Read<T>(answer);
    }

    private async Task<T> PostAsync<T>(string path, object body, CancellationToken cancellationToken) {
      string answer = await _sender.SendAsync(_credentials, HttpMethod.Post, path, body, cancellationToken)
          .ConfigureAwait(false);
      return JsonText.Read<T>(answer);
    }
  }
}
