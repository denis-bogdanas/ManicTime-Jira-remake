namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The fields of a <see cref="JiraIssue"/>.</summary>
  /// <param name="Summary">The summary.</param>
  /// <param name="Project">The project of the issue.</param>
  public record JiraIssueFields(string Summary, JiraProject Project);
}
