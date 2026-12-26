using System;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>A worklog of the user in Jira.</summary>
  /// <param name="TaskKey">The key of the task that holds the worklog.</param>
  /// <param name="Day">The day on which the worklog starts, in the time zone of the Jira profile.</param>
  /// <param name="Worklog">The worklog.</param>
  public record UserWorklog(string TaskKey, DateOnly Day, JiraWorklog Worklog);
}
