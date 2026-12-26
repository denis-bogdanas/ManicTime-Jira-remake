using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>
  /// Gets a new access token with the refresh token. Atlassian replaces the refresh token with each refresh, so requests
  /// that need a refresh at the same time share one. A refresh never signs the user in. After a refusal the plugin keeps
  /// the tokens and remembers the refusal until the user signs in again, which brings a new refresh token.
  /// </summary>
  public class TokenRefresher {
    private readonly AccountClient _accountClient;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TokenRefresher> _logger;

    private readonly Lock _lock = new();

    /// <summary>The running refreshes by refresh token.</summary>
    private readonly Dictionary<string, Task<JiraCredentials>> _running = [];

    /// <summary>The refresh tokens that Atlassian has refused, and the access tokens that came without one.</summary>
    private readonly HashSet<string> _refused = [];

    public TokenRefresher(AccountClient accountClient, TimeProvider timeProvider, ILogger<TokenRefresher> logger) {
      _accountClient = accountClient;
      _timeProvider = timeProvider;
      _logger = logger;
    }

    /// <summary>Throws a <see cref="SignInRequiredException"/> when the credentials need a new sign-in.</summary>
    public void ThrowIfRefused(JiraCredentials credentials) {
      lock (_lock) {
        if (_refused.Contains(GetKey(credentials))) {
          throw new SignInRequiredException();
        }
      }
    }

    /// <summary>
    /// Returns new credentials in the place of <paramref name="used"/> and saves them. Credentials that have been
    /// replaced in the meantime need no refresh. Throws a <see cref="SignInRequiredException"/> after a refusal.
    /// </summary>
    /// <param name="source">The credentials of the connection.</param>
    /// <param name="used">The credentials that are no longer good.</param>
    /// <param name="cancellationToken">Stops the wait. The refresh goes on, so that its tokens are not lost.</param>
    public Task<JiraCredentials> RefreshAsync(
        ICredentialSource source, JiraCredentials used, CancellationToken cancellationToken) {
      lock (_lock) {
        JiraCredentials current = source.Get();
        if (current.AccessToken != used.AccessToken) {
          return Task.FromResult(current);
        }
        ThrowIfRefused(current);
        string key = GetKey(current);
        if (!_running.TryGetValue(key, out Task<JiraCredentials>? refresh)) {
          refresh = Task.Run(() => RunAsync(source, current, key), CancellationToken.None);
          _running.Add(key, refresh);
        }
        return refresh.WaitAsync(cancellationToken);
      }
    }

    private static string GetKey(JiraCredentials credentials) => credentials.RefreshToken ?? credentials.AccessToken;

    /// <summary>
    /// Tells whether an answer of the token endpoint is final. Any other error may be gone at the next attempt.
    /// </summary>
    private static bool IsRefusal(HttpStatusCode status) {
      return (int)status is >= 400 and <= 499
          && status is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);
    }

    private async Task<JiraCredentials> RunAsync(ICredentialSource source, JiraCredentials old, string key) {
      try {
        if (old.RefreshToken == null) {
          throw Refuse(key, null);
        }
        TokenAnswer tokens = await _accountClient.RefreshAsync(old.RefreshToken, CancellationToken.None)
            .ConfigureAwait(false);
        return source.Replace(
            old,
            old with {
              AccessToken = tokens.AccessToken,
              RefreshToken = tokens.RefreshToken ?? old.RefreshToken,
              ExpiresAt = _timeProvider.GetUtcNow().UtcDateTime.AddSeconds(tokens.ExpiresIn),
            });
      } catch (JiraApiException error) when (IsRefusal(error.StatusCode)) {
        throw Refuse(key, error);
      } finally {
        lock (_lock) {
          _running.Remove(key);
        }
      }
    }

    private SignInRequiredException Refuse(string key, JiraApiException? error) {
      var refusal = new SignInRequiredException();
      lock (_lock) {
        _refused.Add(key);
      }
      _logger.LogError(error, "{Message}", refusal.Message);
      return refusal;
    }
  }
}
