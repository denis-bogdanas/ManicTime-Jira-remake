using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Loads the tasks of a connection and turns them into tags.</summary>
  public class TaskImport {
    /// <summary>The number of pages after which an import stops.</summary>
    public const int MaxPages = 100;

    private readonly JiraRequestSender _requestSender;
    private readonly JiraConnections _connections;

    public TaskImport(JiraRequestSender requestSender, JiraConnections connections) {
      _requestSender = requestSender;
      _connections = connections;
    }

    /// <summary>Tells whether the settings hold all that an import needs.</summary>
    public static bool CanLoad(JiraTagSourceSettings settings) {
      return !string.IsNullOrEmpty(settings.CloudId) && !string.IsNullOrEmpty(settings.Username);
    }

    /// <summary>Returns one item with the tags of each task that the settings of a connection choose.</summary>
    public async Task<IReadOnlyList<TagSourceItem>> LoadAsync(
        int connectionId, JiraTagSourceSettings settings, CancellationToken cancellationToken) {
      var client = new JiraClient(_requestSender, new StoredCredentials(_connections, connectionId));
      string query = IssueQuery.Create(settings);
      var items = new List<TagSourceItem>();
      string? pageToken = null;
      for (int page = 1; page <= MaxPages; page++) {
        JiraIssuePage issues = await client.SearchIssuesAsync(query, pageToken, cancellationToken)
            .ConfigureAwait(false);
        items.AddRange(issues.Issues.Select(CreateItem));
        pageToken = issues.NextPageToken;
        if (string.IsNullOrEmpty(pageToken)) {
          break;
        }
      }
      return items;
    }

    private static TagSourceItem CreateItem(JiraIssue issue) {
      return new TagSourceItem {
        Tags = [RemoveCommas(issue.Fields.Project.Name), RemoveCommas($"#{issue.Key} {issue.Fields.Summary}")],
        IsApproved = false,
      };
    }

    /// <summary>Removes the commas, because ManicTime separates tags with them.</summary>
    private static string RemoveCommas(string text) => text.Replace(",", "", StringComparison.Ordinal);
  }
}
