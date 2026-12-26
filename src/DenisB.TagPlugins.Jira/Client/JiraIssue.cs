namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>A Jira issue with the fields that the import reads.</summary>
  /// <param name="Key">The key.</param>
  /// <param name="Fields">The fields.</param>
  public record JiraIssue(string Key, JiraIssueFields Fields);
}
