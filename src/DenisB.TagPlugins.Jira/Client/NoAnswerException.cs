using System;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>A request that got no answer, such as after a network failure.</summary>
  public class NoAnswerException : Exception {
    public NoAnswerException(string request, Exception reason)
        : base($"{request}: Jira gave no answer. {reason.Message}", reason) {
      Request = request;
    }

    /// <summary>The method and the path of the request.</summary>
    public string Request { get; }
  }
}
