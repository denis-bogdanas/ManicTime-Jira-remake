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
    private readonly AccountClient _accountClient;
    private readonly TimeProvider _timeProvider;

    public JiraSignIn(
        OAuthApp app,
        JiraEndpoints endpoints,
        IBrowser browser,
        AccountClient accountClient,
        TimeProvider timeProvider) {
      _app = app;
      _endpoints = endpoints;
      _browser = browser;
      _accountClient = accountClient;
      _timeProvider = timeProvider;
    }

    /// <summary>
    /// Opens the consent page in the browser, waits for the user and returns what the user has granted. The user has
    /// opened at least one site to the plugin.
    /// </summary>
    public async Task<UserGrant> AuthorizeAsync(CancellationToken cancellationToken) {
      var secrets = new SignInSecrets();
      using var listener = CallbackListener.Start(_app, _timeProvider);
      _browser.Open(CreateAuthorizeUrl(listener.RedirectUri, secrets));
      string code = await listener.WaitForCodeAsync(secrets.State, cancellationToken).ConfigureAwait(false);

      TokenAnswer tokens = await _accountClient
          .ExchangeCodeAsync(code, secrets.Verifier, listener.RedirectUri, cancellationToken)
          .ConfigureAwait(false);
      DateTime expiresAt = _timeProvider.GetUtcNow().UtcDateTime.AddSeconds(tokens.ExpiresIn);
      IReadOnlyList<JiraSite> sites = await _accountClient.GetSitesAsync(tokens.AccessToken, cancellationToken)
          .ConfigureAwait(false);
      if (sites.Count == 0) {
        throw new SignInRefusedException("Your account has access to no Jira site.");
      }
      return new UserGrant(tokens.AccessToken, tokens.RefreshToken, expiresAt, sites);
    }

    /// <summary>Finds the account of the user at a site and returns the credentials for the site.</summary>
    public async Task<JiraCredentials> OpenSiteAsync(
        UserGrant grant, JiraSite site, CancellationToken cancellationToken) {
      string accountId = await _accountClient
          .GetAccountIdAsync(grant.AccessToken, site.Id, cancellationToken)
          .ConfigureAwait(false);
      return new JiraCredentials(
          site.Id, site.Url, accountId, grant.AccessToken, grant.RefreshToken, grant.ExpiresAt);
    }

    private string CreateAuthorizeUrl(string redirectUri, SignInSecrets secrets) {
      var parameters = new Dictionary<string, string> {
        ["audience"] = "api.atlassian.com",
        ["client_id"] = _app.ClientId,
        ["scope"] = OAuthApp.Scopes,
        ["redirect_uri"] = redirectUri,
        ["response_type"] = "code",
        ["prompt"] = "consent",
        ["state"] = secrets.State,
        ["code_challenge"] = secrets.Challenge,
        ["code_challenge_method"] = "S256",
      };
      IEnumerable<string> query = parameters.Select(
          parameter => parameter.Key + "=" + Uri.EscapeDataString(parameter.Value));
      return $"{_endpoints.AuthUrl}/authorize?{string.Join('&', query)}";
    }
  }
}
