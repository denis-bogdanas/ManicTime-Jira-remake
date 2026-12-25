namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The base URLs of the Atlassian services that the plugin calls. No URL ends with a slash.</summary>
  /// <param name="AuthUrl">The authorization server, which signs a user in and hands out tokens.</param>
  /// <param name="ApiUrl">The gateway in front of the REST API of every Jira Cloud site.</param>
  public record JiraEndpoints(string AuthUrl, string ApiUrl) {
    /// <summary>The real services.</summary>
    public static readonly JiraEndpoints Atlassian = new("https://auth.atlassian.com", "https://api.atlassian.com");
  }
}
