using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>An answer that a test scripts for <see cref="HttpStub"/>.</summary>
  /// <param name="Status">The HTTP status. The status 0 closes the connection without an answer.</param>
  /// <param name="Body">The body.</param>
  /// <param name="Headers">Further headers of the answer.</param>
  public record StubAnswer(int Status, string Body = "", IReadOnlyDictionary<string, string>? Headers = null) {
    /// <summary>Closes the connection without an answer.</summary>
    public static readonly StubAnswer NoAnswer = new(0);
  }
}
