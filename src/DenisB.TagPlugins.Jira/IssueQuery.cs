using System.Collections.Generic;
using System.Linq;
using DenisB.TagPlugins.Jira.Settings;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Creates the JQL query that finds the issues of a connection.</summary>
  public static class IssueQuery {
    /// <summary>
    /// Returns the query for the stored projects, statuses and assignee of a connection. An empty list stands for all, so
    /// the query does not name what it leaves open.
    /// </summary>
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
      if (parts.Count == 0) {
        // Jira Cloud refuses a query without a restriction.
        parts.Add("project is not EMPTY");
      }
      return $"{string.Join(" and ", parts)} ORDER BY createdDate DESC";
    }
  }
}
