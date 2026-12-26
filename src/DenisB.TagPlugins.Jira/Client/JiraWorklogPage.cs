using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The answer to a request for the worklogs of an issue.</summary>
  /// <param name="Worklogs">The worklogs.</param>
  public record JiraWorklogPage(IReadOnlyList<JiraWorklog> Worklogs);
}
