using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>A request that <see cref="HttpStub"/> received.</summary>
  /// <param name="Method">The method, such as <c>GET</c>.</param>
  /// <param name="Path">The path without the query string.</param>
  /// <param name="Query">The parameters of the query string, decoded.</param>
  /// <param name="Headers">The headers. The names are compared without regard to case.</param>
  /// <param name="Body">The body, or an empty string.</param>
  public record RecordedRequest(
      string Method,
      string Path,
      IReadOnlyDictionary<string, string> Query,
      IReadOnlyDictionary<string, string> Headers,
      string Body) {
    /// <summary>The body, read as JSON.</summary>
    public JsonNode Json => JsonNode.Parse(Body)!;

    /// <inheritdoc />
    public override string ToString() => $"{Method} {Path}";
  }
}
