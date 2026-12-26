using System;
using System.Net;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>An answer of Jira or of the token endpoint that reports an error.</summary>
  public class JiraApiException : Exception {
    public JiraApiException(Answer answer)
        : base($"{answer.Request}: StatusCode: {(int)answer.StatusCode}, Content: {answer.Content}") {
      Answer = answer;
    }

    /// <summary>The answer.</summary>
    public Answer Answer { get; }

    /// <summary>The status of the answer.</summary>
    public HttpStatusCode StatusCode => Answer.StatusCode;
  }
}
