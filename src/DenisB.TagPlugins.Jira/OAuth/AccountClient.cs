using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>The requests of a sign-in: tokens, sites and account.</summary>
  public class AccountClient {
    private readonly OAuthApp _app;
    private readonly JiraEndpoints _endpoints;
    private readonly IHttpSender _sender;

    public AccountClient(OAuthApp app, JiraEndpoints endpoints, IHttpSender sender) {
      _app = app;
      _endpoints = endpoints;
      _sender = sender;
    }

    /// <summary>
    /// Exchanges the code of a callback for tokens. The PKCE verifier and the redirect URI are those of the authorize
    /// request.
    /// </summary>
    public Task<TokenAnswer> ExchangeCodeAsync(
        string? code, string verifier, string redirectUri, CancellationToken cancellationToken) {
      return RequestTokensAsync(
          new {
            grant_type = "authorization_code",
            client_id = _app.ClientId,
            client_secret = _app.ClientSecret,
            code,
            code_verifier = verifier,
            redirect_uri = redirectUri,
          },
          cancellationToken);
    }

    /// <summary>Gets new tokens with a refresh token.</summary>
    public Task<TokenAnswer> RefreshAsync(string refreshToken, CancellationToken cancellationToken) {
      return RequestTokensAsync(
          new {
            grant_type = "refresh_token",
            client_id = _app.ClientId,
            client_secret = _app.ClientSecret,
            refresh_token = refreshToken,
          },
          cancellationToken);
    }

    /// <summary>Returns the Jira sites that an access token reaches.</summary>
    public async Task<IReadOnlyList<JiraSite>> GetSitesAsync(string accessToken, CancellationToken cancellationToken) {
      string answer = await GetAsync("/oauth/token/accessible-resources", accessToken, cancellationToken)
          .ConfigureAwait(false);
      return JsonText.Read<JiraSite[]>(answer);
    }

    /// <summary>Returns the account id of the user at a site.</summary>
    public async Task<string> GetAccountIdAsync(
        string accessToken, string cloudId, CancellationToken cancellationToken) {
      string answer = await GetAsync($"/ex/jira/{cloudId}/rest/api/2/myself", accessToken, cancellationToken)
          .ConfigureAwait(false);
      return JsonText.Read<JiraUser>(answer).AccountId;
    }

    private async Task<TokenAnswer> RequestTokensAsync(object body, CancellationToken cancellationToken) {
      using var request = new HttpRequestMessage(HttpMethod.Post, _endpoints.AuthUrl + "/oauth/token") {
        Content = JsonText.ToContent(body),
      };
      return JsonText.Read<TokenAnswer>(await SendAsync(request, cancellationToken).ConfigureAwait(false));
    }

    private async Task<string> GetAsync(string path, string accessToken, CancellationToken cancellationToken) {
      using var request = new HttpRequestMessage(HttpMethod.Get, _endpoints.ApiUrl + path);
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
      return await SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      using HttpResponseMessage response = await _sender.SendAsync(request, cancellationToken).ConfigureAwait(false);
      return await Answer.ReadAsync(response, cancellationToken).ConfigureAwait(false);
    }
  }
}
