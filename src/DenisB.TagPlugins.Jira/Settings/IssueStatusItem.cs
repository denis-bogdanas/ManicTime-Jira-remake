namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>A task status of the import filter.</summary>
  /// <param name="Id">The id of the status in Jira.</param>
  /// <param name="StatusName">The name.</param>
  public record IssueStatusItem(string Id, string StatusName);
}
