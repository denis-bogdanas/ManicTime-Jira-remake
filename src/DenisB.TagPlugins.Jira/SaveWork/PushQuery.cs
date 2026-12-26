using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DenisB.TagPlugins.Jira.Settings;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Creates the JQL queries of a push.</summary>
  public static class PushQuery {
    /// <summary>
    /// Returns the query that finds the tasks with a worklog of the user on the days of a range. Jira cuts the days in
    /// the time zone of the profile.
    /// </summary>
    public static string FindWorklogs(DateOnly from, DateOnly to) {
      return string.Create(
          CultureInfo.InvariantCulture,
          $"worklogAuthor = currentUser() AND worklogDate >= \"{from:yyyy-MM-dd}\" AND worklogDate <= \"{to:yyyy-MM-dd}\"");
    }

    /// <summary>Returns the query that finds the tasks on which the user may log work.</summary>
    public static string FindTasks(IEnumerable<string> keys, JiraTagSourceSettings settings) {
      IEnumerable<string> names = keys.Select(key => $"'{key.ToLowerInvariant()}'").Distinct();
      string assignee = settings.IssuesAssignedOption == IssuesAssignedOption.Assigned
          ? $" and assignee = '{settings.Username}'"
          : "";
      return $"issue in ({string.Join(", ", names)})"
          + $" and project in (projectsWhereUserHasPermission('Work on issues')){assignee} ORDER BY createdDate DESC";
    }
  }
}
