using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.OAuth;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The Jira REST calls of the plugin, for one connection.</summary>
  public class JiraClient {
    private readonly JiraRequestSender _sender;
    private readonly ICredentialSource _credentials;

    public JiraClient(JiraRequestSender sender, ICredentialSource credentials) {
      _sender = sender;
      _credentials = credentials;
    }

    /// <summary>Returns the user of the connection.</summary>
    public Task<JiraUser> GetMyselfAsync(CancellationToken cancellationToken) {
      return GetAsync<JiraUser>("/rest/api/2/myself", cancellationToken);
    }

    /// <summary>Returns the worklogs of an issue. An issue that does not exist has none.</summary>
    public async Task<IReadOnlyList<JiraWorklog>> GetWorklogsAsync(
        string issueKey, CancellationToken cancellationToken) {
      try {
        JiraWorklogPage page = await GetAsync<JiraWorklogPage>(GetWorklogPath(issueKey), cancellationToken)
            .ConfigureAwait(false);
        return page.Worklogs;
      } catch (JiraApiException error) when (error.StatusCode == HttpStatusCode.NotFound) {
        return [];
      }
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
  }
}
