namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>An issue status of a Jira site.</summary>
  /// <param name="Id">The id.</param>
  /// <param name="Name">The name.</param>
  public record JiraStatus(string Id, string Name);
}
