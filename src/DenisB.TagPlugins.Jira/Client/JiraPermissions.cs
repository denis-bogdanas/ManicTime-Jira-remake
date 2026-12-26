using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The answer to a permission check.</summary>
  /// <param name="Permissions">The checked permissions by key.</param>
  public record JiraPermissions(IReadOnlyDictionary<string, JiraPermission> Permissions);
}
