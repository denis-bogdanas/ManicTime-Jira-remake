namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>One permission in the answer to a permission check.</summary>
  /// <param name="HavePermission">Whether the user has the permission.</param>
  public record JiraPermission(bool HavePermission);
}
