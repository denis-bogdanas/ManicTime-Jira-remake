using System;
using System.Net;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>An answer of Jira or of the token endpoint that reports an error.</summary>
  public class JiraApiException : Exception {
    public JiraApiException(HttpStatusCode statusCode, string content)
        : base($"StatusCode: {(int)statusCode}, Content: {content}") {
      StatusCode = statusCode;
    }

    /// <summary>The status of the answer.</summary>
    public HttpStatusCode StatusCode { get; }
  }
}
