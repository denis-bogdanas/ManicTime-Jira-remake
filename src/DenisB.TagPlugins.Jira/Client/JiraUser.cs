namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>A Jira user.</summary>
  /// <param name="AccountId">The Atlassian account id.</param>
  /// <param name="TimeZone">The time zone of the profile, such as <c>Europe/Berlin</c>.</param>
  public record JiraUser(string AccountId, string? TimeZone = null);
}
