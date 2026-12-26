using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.OAuth;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>
  /// Sends requests to the Jira Cloud site of a connection. It refreshes the access token before a request when the token
  /// expires soon, and once more when Jira refuses the token.
  /// </summary>
  public class JiraRequestSender {
    private static readonly TimeSpan _refreshAhead = TimeSpan.FromMinutes(5);

    private readonly JiraEndpoints _endpoints;
    private readonly IHttpSender _sender;
    private readonly TokenRefresher _tokenRefresher;
    private readonly TimeProvider _timeProvider;

    public JiraRequestSender(
        JiraEndpoints endpoints, IHttpSender sender, TokenRefresher tokenRefresher, TimeProvider timeProvider) {
      _endpoints = endpoints;
      _sender = sender;
      _tokenRefresher = tokenRefresher;
      _timeProvider = timeProvider;
    }

    /// <summary>
    /// Sends a request and returns the content of the answer. Throws a <see cref="JiraApiException"/> when the answer
    /// reports an error, a <see cref="NoAnswerException"/> when there is none, and a
    /// <see cref="SignInRequiredException"/> when the connection needs a new sign-in.
    /// </summary>
    /// <param name="source">The credentials of the connection.</param>
    /// <param name="method">The method.</param>
    /// <param name="path">The path below the site, with the query.</param>
    /// <param name="body">The object to send as JSON, or null.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    public async Task<string> SendAsync(
        ICredentialSource source,
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken) {
      JiraCredentials credentials = source.Get();
      _tokenRefresher.ThrowIfRefused(credentials);
      if (credentials.ExpiresAt < _timeProvider.GetUtcNow().UtcDateTime + _refreshAhead) {
        credentials = await _tokenRefresher.RefreshAsync(source, credentials, cancellationToken).ConfigureAwait(false);
      }
      Answer answer = await SendOnceAsync(credentials, method, path, body, cancellationToken).ConfigureAwait(false);
      if (answer.StatusCode == HttpStatusCode.Unauthorized) {
        credentials = await _tokenRefresher.RefreshAsync(source, credentials, cancellationToken).ConfigureAwait(false);
        answer = await SendOnceAsync(credentials, method, path, body, cancellationToken).ConfigureAwait(false);
      }
      return answer.GetContent();
    }

    private async Task<Answer> SendOnceAsync(
        JiraCredentials credentials,
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken) {
      using var request = new HttpRequestMessage(method, $"{_endpoints.ApiUrl}/ex/jira/{credentials.CloudId}{path}") {
        Content = body == null ? null : JsonText.ToContent(body),
      };
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
      return await Answer.GetAsync(_sender, request, path.Split('?')[0], cancellationToken).ConfigureAwait(false);
    }
  }
}
