namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>A Jira project of the import filter.</summary>
  /// <param name="Key">The key, such as <c>TEST</c>.</param>
  /// <param name="ProjectName">The name.</param>
  public record ProjectItem(string Key, string ProjectName);
}
