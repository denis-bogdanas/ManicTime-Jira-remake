namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>A Jira Cloud site that the user has opened to the plugin.</summary>
  /// <param name="Id">The cloud id.</param>
  /// <param name="Name">The name.</param>
  /// <param name="Url">The URL.</param>
  public record JiraSite(string Id, string Name, string Url);
}
