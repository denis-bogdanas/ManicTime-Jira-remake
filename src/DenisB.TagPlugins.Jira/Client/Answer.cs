using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The answer to a request.</summary>
  /// <param name="Request">The method and the path of the request.</param>
  /// <param name="StatusCode">The status.</param>
  /// <param name="Content">The content, or the reason of the refusal when Jira asks for a captcha.</param>
  public record Answer(string Request, HttpStatusCode StatusCode, string Content) {
    private const string _captchaText =
        "JIRA's CAPTCHA feature has been triggered. Please login in JIRA application to confirm CAPTCHA.";

    /// <summary>
    /// Sends a request and reads its answer. Throws a <see cref="NoAnswerException"/> when there is none.
    /// </summary>
    /// <param name="sender">The sender.</param>
    /// <param name="request">The request.</param>
    /// <param name="path">The path that error messages name.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    public static async Task<Answer> GetAsync(
        IHttpSender sender, HttpRequestMessage request, string path, CancellationToken cancellationToken) {
      string name = $"{request.Method} {path}";
      try {
        using HttpResponseMessage response = await sender.SendAsync(request, cancellationToken).ConfigureAwait(false);
        string content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return new Answer(name, response.StatusCode, IsCaptchaRequired(response) ? _captchaText : content);
      } catch (Exception error) when (
          error is HttpRequestException or IOException or OperationCanceledException
              && !cancellationToken.IsCancellationRequested) {
        // The HTTP client reports the end of its waiting time as a cancellation.
        throw new NoAnswerException(name, error);
      }
    }

    /// <summary>
    /// Returns the content. Throws a <see cref="JiraApiException"/> when the answer reports an error.
    /// </summary>
    public string GetContent() {
      return (int)StatusCode is >= 200 and < 300 ? Content : throw new JiraApiException(this);
    }

    /// <summary>Returns the message of an answer that reports an error, or the content when it has no known form.</summary>
    public string GetErrorMessage() {
      try {
        if (JsonNode.Parse(Content) is JsonObject body) {
          IEnumerable<JsonNode?> texts = [
            .. body["errorMessages"] as JsonArray ?? [],
            .. (body["errors"] as JsonObject ?? []).Select(error => error.Value),
            body["message"],
            body["error_description"],
          ];
          string message = string.Join(" ", texts.Where(text => text != null));
          return message.Length > 0 ? message : Content;
        }
      } catch (JsonException) {
        // The content is no JSON, such as the page of a proxy server.
      }
      return Content;
    }

    private static bool IsCaptchaRequired(HttpResponseMessage response) {
      return !response.IsSuccessStatusCode
          && response.Headers.TryGetValues("X-Seraph-LoginReason", out IEnumerable<string>? reasons)
          && reasons.Any(reason => reason.Contains("AUTHENTICATION_DENIED", StringComparison.Ordinal));
    }
  }
}
