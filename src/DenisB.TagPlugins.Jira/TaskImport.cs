using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Loads the tasks of a connection and turns them into tags.</summary>
  public class TaskImport {
    /// <summary>The number of pages after which an import stops.</summary>
    public const int MaxPages = 100;

    /// <summary>The number of tasks after which an import stops. A page of Jira Cloud holds 100.</summary>
    public const int MaxTasks = 100 * MaxPages;

    private readonly JiraClientFactory _clientFactory;
    private readonly ILogger<TaskImport> _logger;

    public TaskImport(JiraClientFactory clientFactory, ILogger<TaskImport> logger) {
      _clientFactory = clientFactory;
      _logger = logger;
    }

    /// <summary>Tells whether the settings hold all that an import needs.</summary>
    public static bool CanLoad(JiraTagSourceSettings settings) {
      return !string.IsNullOrEmpty(settings.CloudId) && !string.IsNullOrEmpty(settings.Username);
    }

    /// <summary>Tells whether an import with either settings asks for the same tasks.</summary>
    public static bool IsSameChoice(JiraTagSourceSettings a, JiraTagSourceSettings b) {
      return CanLoad(a) == CanLoad(b) && a.CloudId == b.CloudId && IssueQuery.Create(a) == IssueQuery.Create(b);
    }

    /// <summary>Returns one item with the tags of each task that the settings of a connection choose.</summary>
    public async Task<IReadOnlyList<TagSourceItem>> LoadAsync(
        int connectionId, JiraTagSourceSettings settings, CancellationToken cancellationToken) {
      JiraClient client = _clientFactory.Create(connectionId);
      string query = IssueQuery.Create(settings);
      var items = new List<TagSourceItem>();
      string? pageToken = null;
      for (int page = 1; page <= MaxPages; page++) {
        JiraIssuePage issues = await client.SearchIssuesAsync(query, pageToken, cancellationToken)
            .ConfigureAwait(false);
        items.AddRange(issues.Issues.Select(CreateItem));
        pageToken = issues.NextPageToken;
        if (string.IsNullOrEmpty(pageToken)) {
          return items;
        }
      }
      _logger.LogWarning(
          "The import stopped at its cap of {MaxTasks} tasks. More tasks in Jira match the settings of the connection.",
          MaxTasks);
      return items;
    }

    /// <summary>
    /// Returns the item of a task with its two tags: the name of the project, and the key of the task with its summary.
    /// The summary stands in the tag as JSON text, in double quotes, as Newtonsoft.Json writes a string. ManicTime's own
    /// Jira plugin builds the tag in this way, and a task has to have the same tag with both plugins.
    /// </summary>
    private static TagSourceItem CreateItem(JiraIssue issue) {
      string summary = JsonConvert.SerializeObject(issue.Fields.Summary);
      return new TagSourceItem {
        Tags = [RemoveCommas(issue.Fields.Project.Name), RemoveCommas($"#{issue.Key} {summary}")],
        IsApproved = false,
      };
    }

    /// <summary>Removes the commas, because ManicTime separates tags with them.</summary>
    private static string RemoveCommas(string text) => text.Replace(",", "", StringComparison.Ordinal);
  }
}
