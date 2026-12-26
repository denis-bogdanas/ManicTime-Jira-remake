using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>Gets a new access token with the refresh token, or with a new sign-in when that is not possible.</summary>
  public class TokenRefresher {
    private readonly AccountClient _accountClient;
    private readonly JiraSignIn _signIn;
    private readonly TimeProvider _timeProvider;

    public TokenRefresher(AccountClient accountClient, JiraSignIn signIn, TimeProvider timeProvider) {
      _accountClient = accountClient;
      _signIn = signIn;
      _timeProvider = timeProvider;
    }

    /// <summary>Replaces the credentials of a connection by new ones and returns them.</summary>
    public async Task<JiraCredentials> RefreshAsync(ICredentialSource source, CancellationToken cancellationToken) {
      JiraCredentials credentials = await GetNewAsync(source.Get(), cancellationToken).ConfigureAwait(false);
      source.Save(credentials);
      return credentials;
    }

    private async Task<JiraCredentials> GetNewAsync(JiraCredentials old, CancellationToken cancellationToken) {
      if (old.RefreshToken == null) {
        return await SignInAsync(old, cancellationToken).ConfigureAwait(false);
      }
      TokenAnswer tokens;
      try {
        tokens = await _accountClient.RefreshAsync(old.RefreshToken, cancellationToken).ConfigureAwait(false);
      } catch (JiraApiException error) when (error.Message.Contains("authorization_expired")) {
        return await SignInAsync(old, cancellationToken).ConfigureAwait(false);
      }
      DateTime expiresAt = _timeProvider.GetUtcNow().UtcDateTime.AddSeconds(tokens.ExpiresIn);
      IReadOnlyList<JiraSite> sites = await _accountClient.GetSitesAsync(tokens.AccessToken, cancellationToken)
          .ConfigureAwait(false);
      string accountId = await _accountClient.GetAccountIdAsync(tokens.AccessToken, sites[0].Id, cancellationToken)
          .ConfigureAwait(false);
      return new JiraCredentials(
          sites[0].Id,
          sites[0].Url,
          accountId,
          tokens.AccessToken,
          tokens.RefreshToken ?? old.RefreshToken,
          expiresAt);
    }

    private async Task<JiraCredentials> SignInAsync(JiraCredentials old, CancellationToken cancellationToken) {
      UserGrant grant = await _signIn.AuthorizeAsync(cancellationToken).ConfigureAwait(false);
      JiraSite site = grant.Sites.FirstOrDefault(site => site.Id == old.CloudId, grant.Sites[0]);
      return await _signIn.OpenSiteAsync(grant, site, cancellationToken).ConfigureAwait(false);
    }
  }
}
