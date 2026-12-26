using System;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.LiveTests.Support;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.LiveTests {
  /// <summary>Live tests of the token refresh.</summary>
  public class RequestTest(LiveSite site) {
    [Fact]
    [Case("T2.2-2")]
    public async Task RefreshesATokenThatExpiresSoon() {
      site.StartOnNewDay();
      JiraCredentials old = Change(credentials => credentials with { ExpiresAt = DateTime.UtcNow.AddMinutes(2) });

      JiraUser user = await site.Client.GetMyselfAsync(CancellationToken.None);

      Assert.Equal(site.User, user);
      Assert.Equal(["POST /oauth/token 200", "GET /rest/api/2/myself 200"], site.Http.Calls);
      Assert.True(site.Credentials.AccessToken != old.AccessToken, "The access token is the old one.");
      Assert.True(site.Credentials.RefreshToken != old.RefreshToken, "The refresh token is the old one.");
      Assert.True(site.Credentials.ExpiresAt > DateTime.UtcNow.AddMinutes(30));
    }

    [Fact]
    [Case("T2.2-3")]
    public async Task RefreshesATokenThatJiraRefuses() {
      site.StartOnNewDay();
      Change(credentials => credentials with { AccessToken = "refused", ExpiresAt = DateTime.UtcNow.AddHours(1) });

      Assert.Equal(site.User, await site.Client.GetMyselfAsync(CancellationToken.None));
      Assert.Equal(
          ["GET /rest/api/2/myself 401", "POST /oauth/token 200", "GET /rest/api/2/myself 200"], site.Http.Calls);
    }

    private JiraCredentials Change(Func<JiraCredentials, JiraCredentials> change) {
      return site.Connections.Update(
          site.ConnectionId, settings => settings.WithCredentials(change(settings.GetCredentials())))
          .GetCredentials();
    }
  }
}
