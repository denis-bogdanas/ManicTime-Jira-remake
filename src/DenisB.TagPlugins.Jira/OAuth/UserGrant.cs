using System;
using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>What the user has granted to the plugin in the browser.</summary>
  /// <param name="AccessToken">The access token.</param>
  /// <param name="RefreshToken">The refresh token.</param>
  /// <param name="ExpiresAt">The time in UTC at which the access token expires.</param>
  /// <param name="Sites">The Jira sites that the token reaches.</param>
  public record UserGrant(
      string AccessToken, string? RefreshToken, DateTime ExpiresAt, IReadOnlyList<JiraSite> Sites) {
    /// <summary>Returns a text without the tokens.</summary>
    public override string ToString() => $"Grant for {Sites.Count} sites";
  }
}
