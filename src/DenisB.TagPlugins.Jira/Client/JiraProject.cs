namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>A Jira project.</summary>
  /// <param name="Key">The key.</param>
  /// <param name="Name">The name.</param>
  public record JiraProject(string Key, string Name);
}
