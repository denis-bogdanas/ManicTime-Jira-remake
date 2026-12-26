using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The answer to a request for the worklogs of an issue.</summary>
  /// <param name="Worklogs">The worklogs of the page.</param>
  /// <param name="Total">The number of worklogs on all pages.</param>
  public record JiraWorklogPage(IReadOnlyList<JiraWorklog> Worklogs, int Total);
}
