using System.Collections.Generic;
using System.Linq;
using DenisB.TagPlugins.Jira.Settings;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Creates the JQL query that finds the issues of a connection.</summary>
  public static class IssueQuery {
    /// <summary>Returns the query for the stored projects, statuses and assignee of a connection.</summary>
    public static string Create(JiraTagSourceSettings settings) {
      var parts = new List<string>();
      if (settings.ProjectModelItems is { Count: > 0 } projects) {
        parts.Add($"project in ({string.Join(", ", projects.Select(project => $"'{project.Key}'"))})");
      }
      if (settings.IssueStatusesModelItems is { Count: > 0 } statuses) {
        parts.Add($"status in ({string.Join(", ", statuses.Select(status => status.Id))})");
      }
      if (settings.IssuesAssignedOption == IssuesAssignedOption.Assigned) {
        parts.Add($"assignee = '{settings.Username}'");
      }
      return $"{string.Join(" and ", parts)} ORDER BY createdDate DESC".TrimStart();
    }
  }
}
