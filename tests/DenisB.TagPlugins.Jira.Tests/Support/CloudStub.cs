using System;
using System.Net.Http;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Settings;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>
  /// A stub in the place of Atlassian and of the browser, with the services of the plugin that talk to it. The stub knows
  /// one user with one site, and it answers the sign-in and the refresh of a token.
  /// </summary>
  public sealed class CloudStub : IDisposable {
    /// <summary>The path of the REST API of the site.</summary>
    public const string Site = "/ex/jira/cloud-1";

    /// <summary>The time at which a test starts.</summary>
    public static readonly DateTimeOffset Start = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The credentials that the plugin holds at the start of a test. They expire in 30 minutes.</summary>
    public static readonly JiraCredentials Credentials =
        new("cloud-1", "account-1", "stored-access", "stored-refresh", Start.UtcDateTime.AddMinutes(30));

    private readonly TestHttpSender _httpSender = new();

    public CloudStub() {
      App = new OAuthApp("client", "secret", [HttpStub.FindFreePort()]);
      AccountClient = new AccountClient(App, Http.Endpoints, _httpSender);
      SignIn = new JiraSignIn(
          App, Http.Endpoints, Browser, new CallbackListener(App, Clock), AccountClient, Clock);
      Connections = new JiraConnections(Store);
      RequestSender = new JiraRequestSender(
          Http.Endpoints, _httpSender, new TokenRefresher(AccountClient, SignIn, Clock), Clock);

      Http.On(HttpMethod.Post, "/oauth/token")
          .Reply(200, """{"access_token":"new-access","refresh_token":"new-refresh","expires_in":3600}""");
      Http.On(HttpMethod.Get, "/oauth/token/accessible-resources")
          .Reply(200, """[{"id":"cloud-1","name":"One","url":"https://one.example.com","scopes":[]}]""");
      Http.On(HttpMethod.Get, Site + "/rest/api/2/myself")
          .Reply(200, """{"accountId":"account-1","timeZone":"Etc/UTC"}""");
    }

    /// <summary>The HTTP stub, for the requests of a test.</summary>
    public HttpStub Http { get; } = new();

    /// <summary>The browser.</summary>
    public TestBrowser Browser { get; } = new();

    /// <summary>The clock. It stands at <see cref="Start"/> until the test moves it.</summary>
    public TestTimeProvider Clock { get; } = new(Start);

    /// <summary>The stored connections.</summary>
    public TestConnectionStore Store { get; } = new();

    /// <summary>The stored connections, as the plugin sees them.</summary>
    public JiraConnections Connections { get; }

    /// <summary>The OAuth app. Its callback port is free.</summary>
    public OAuthApp App { get; }

    /// <summary>The requests of a sign-in.</summary>
    public AccountClient AccountClient { get; }

    /// <summary>The sign-in.</summary>
    public JiraSignIn SignIn { get; }

    /// <summary>The sender of the Jira requests.</summary>
    public JiraRequestSender RequestSender { get; }

    /// <inheritdoc />
    public void Dispose() {
      Browser.Dispose();
      _httpSender.Dispose();
      Http.Dispose();
    }
  }
}
