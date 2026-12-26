using System.Text.Json.Serialization;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>The answer of the token endpoint.</summary>
  /// <param name="AccessToken">The access token.</param>
  /// <param name="RefreshToken">The refresh token.</param>
  /// <param name="ExpiresIn">The lifetime of the access token in seconds.</param>
  public record TokenAnswer(
      [property: JsonPropertyName("access_token")] string AccessToken,
      [property: JsonPropertyName("refresh_token")] string? RefreshToken,
      [property: JsonPropertyName("expires_in")] int ExpiresIn) {
    /// <summary>Returns a text without the tokens.</summary>
    public override string ToString() => nameof(TokenAnswer);
  }
}
