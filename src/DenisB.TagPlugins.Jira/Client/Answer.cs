using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>Reads an answer, and turns an answer that reports an error into an exception.</summary>
  public static class Answer {
    private const string _captchaText =
        "JIRA's CAPTCHA feature has been triggered. Please login in JIRA application to confirm CAPTCHA.";

    /// <summary>
    /// Returns the content of an answer. Throws a <see cref="JiraApiException"/> when the answer reports an error.
    /// </summary>
    public static async Task<string> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken) {
      string content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
      if (response.IsSuccessStatusCode) {
        return content;
      }
      throw new JiraApiException(response.StatusCode, IsCaptchaRequired(response) ? _captchaText : content);
    }

    private static bool IsCaptchaRequired(HttpResponseMessage response) {
      return response.Headers.TryGetValues("X-Seraph-LoginReason", out IEnumerable<string>? reasons)
          && reasons.Any(reason => reason.Contains("AUTHENTICATION_DENIED", StringComparison.Ordinal));
    }
  }
}
