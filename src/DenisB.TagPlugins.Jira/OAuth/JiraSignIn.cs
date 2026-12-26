using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>
  /// Signs a user in to Jira Cloud: the user approves the plugin in the browser, and the plugin exchanges the code of the
  /// callback for tokens.
  /// </summary>
  public class JiraSignIn {
    private readonly OAuthApp _app;
    private readonly JiraEndpoints _endpoints;
    private readonly IBrowser _browser;
    private readonly CallbackListener _listener;
    private readonly AccountClient _accountClient;
    private readonly TimeProvider _timeProvider;

    public JiraSignIn(
        OAuthApp app,
        JiraEndpoints endpoints,
        IBrowser browser,
        CallbackListener listener,
        AccountClient accountClient,
        TimeProvider timeProvider) {
      _app = app;
      _endpoints = endpoints;
      _browser = browser;
      _listener = listener;
      _accountClient = accountClient;
      _timeProvider = timeProvider;
    }

    /// <summary>Runs the sign-in and returns the credentials of the user.</summary>
    public async Task<JiraCredentials> SignInAsync(CancellationToken cancellationToken) {
      string redirectUri = _listener.RedirectUri;
      _browser.Open(CreateAuthorizeUrl(redirectUri));
      string? code = await _listener.WaitForCodeAsync(cancellationToken).ConfigureAwait(false);

      TokenAnswer tokens = await _accountClient.ExchangeCodeAsync(code, redirectUri, cancellationToken)
          .ConfigureAwait(false);
      DateTime expiresAt = _timeProvider.GetUtcNow().UtcDateTime.AddSeconds(tokens.ExpiresIn);
      IReadOnlyList<JiraSite> sites = await _accountClient.GetSitesAsync(tokens.AccessToken, cancellationToken)
          .ConfigureAwait(false);
      string cloudId = sites[0].Id;
      string accountId = await _accountClient.GetAccountIdAsync(tokens.AccessToken, cloudId, cancellationToken)
          .ConfigureAwait(false);
      return new JiraCredentials(cloudId, accountId, tokens.AccessToken, tokens.RefreshToken!, expiresAt);
    }

    private string CreateAuthorizeUrl(string redirectUri) {
      var parameters = new Dictionary<string, string> {
        ["audience"] = "api.atlassian.com",
        ["client_id"] = _app.ClientId,
        ["scope"] = OAuthApp.Scopes,
        ["redirect_uri"] = redirectUri,
        ["response_type"] = "code",
        ["prompt"] = "consent",
      };
      IEnumerable<string> query = parameters.Select(
          parameter => parameter.Key + "=" + Uri.EscapeDataString(parameter.Value));
      return $"{_endpoints.AuthUrl}/authorize?{string.Join('&', query)}";
    }
  }
}
