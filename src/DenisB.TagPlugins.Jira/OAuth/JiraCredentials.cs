using System;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>What the plugin needs for a request to a Jira Cloud site.</summary>
  /// <param name="CloudId">The id of the site.</param>
  /// <param name="SiteUrl">The URL of the site, or null when it is not known.</param>
  /// <param name="AccountId">The Atlassian account id of the user.</param>
  /// <param name="AccessToken">The access token.</param>
  /// <param name="RefreshToken">The refresh token, or null when none is stored.</param>
  /// <param name="ExpiresAt">The time in UTC at which the access token expires.</param>
  public record JiraCredentials(
      string CloudId,
      string? SiteUrl,
      string AccountId,
      string AccessToken,
      string? RefreshToken,
      DateTime ExpiresAt) {
    /// <summary>Returns a text without the tokens.</summary>
    public override string ToString() => $"Credentials of {AccountId} for {CloudId}";
  }
}
