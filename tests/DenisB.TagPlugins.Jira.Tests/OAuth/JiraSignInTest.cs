using System;
using System.Collections.Specialized;
using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.OAuth {
  /// <summary>Tests of the sign-in, with a stub in the place of Atlassian and of the browser.</summary>
  public sealed class JiraSignInTest : IDisposable {
    private static readonly DateTimeOffset _now = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    private readonly HttpStub _stub = new();
    private readonly TestHttpSender _sender = new();
    private readonly TestBrowser _browser = new();
    private readonly TestTimeProvider _clock = new(_now);
    private readonly OAuthApp _app = new("client", "secret", [HttpStub.FindFreePort()]);
    private readonly CancellationTokenSource _cancel = new();
    private readonly JiraSignIn _signIn;

    public JiraSignInTest() {
      _signIn = new JiraSignIn(
          _app,
          _stub.Endpoints,
          _browser,
          new CallbackListener(_app, _clock),
          new AccountClient(_app, _stub.Endpoints, _sender),
          _clock);
      _stub.On(HttpMethod.Post, "/oauth/token")
          .Reply(
            200,
            """{"access_token":"access","refresh_token":"refresh","expires_in":3600,"token_type":"Bearer"}""");
      _stub.On(HttpMethod.Get, "/oauth/token/accessible-resources")
          .Reply(200, """[{"id":"cloud-1","name":"One","url":"https://one.example.com","scopes":[]}]""");
      _stub.On(HttpMethod.Get, "/ex/jira/cloud-1/rest/api/2/myself").Reply(200, """{"accountId":"account-1"}""");
    }

    private string _redirectUri => $"http://localhost:{_app.CallbackPorts[0]}/jiracallback/";

    public void Dispose() {
      _cancel.Dispose();
      _browser.Dispose();
      _sender.Dispose();
      _stub.Dispose();
    }

    [Fact]
    [Case("T2.1-1")]
    public async Task ExchangesTheCodeAndReturnsTheCredentials() {
      Task<JiraCredentials> signIn = _signIn.SignInAsync(_cancel.Token);
      NameValueCollection authorize = await _browser.GetParametersAsync();
      using HttpResponseMessage page = await _browser.OpenCallbackAsync("code=the-code");
      JiraCredentials credentials = await signIn;

      Assert.StartsWith(_stub.Url + "/authorize?", await _browser.OpenedUrl);
      Assert.Equal("api.atlassian.com", authorize["audience"]);
      Assert.Equal("client", authorize["client_id"]);
      Assert.Equal("read:jira-user read:jira-work write:jira-work offline_access", authorize["scope"]);
      Assert.Equal(_redirectUri, authorize["redirect_uri"]);
      Assert.Equal("code", authorize["response_type"]);
      Assert.Equal("consent", authorize["prompt"]);

      Assert.Equal(HttpStatusCode.OK, page.StatusCode);
      Assert.Contains(
          "Jira authentication successful. You may now close this page.",
          await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

      Assert.Equal(
          new JiraCredentials("cloud-1", "account-1", "access", "refresh", _now.UtcDateTime.AddHours(1)), credentials);
      Assert.Equal(
          ["POST /oauth/token", "GET /oauth/token/accessible-resources", "GET /ex/jira/cloud-1/rest/api/2/myself"],
          Array.ConvertAll([.. _stub.Requests], request => request.ToString()));
      JsonNode body = _stub.Requests[0].Json;
      Assert.Equal("authorization_code", (string?)body["grant_type"]);
      Assert.Equal("client", (string?)body["client_id"]);
      Assert.Equal("secret", (string?)body["client_secret"]);
      Assert.Equal("the-code", (string?)body["code"]);
      Assert.Equal("Bearer access", _stub.Requests[1].Headers["Authorization"]);
      Assert.Equal("Bearer access", _stub.Requests[2].Headers["Authorization"]);
    }

    [Fact]
    [Case("T2.1-2")]
    public async Task FailsAfterTwoMinutesWithoutACallback() {
      Task<JiraCredentials> signIn = _signIn.SignInAsync(_cancel.Token);
      await _browser.OpenedUrl;
      _clock.Advance(TimeSpan.FromSeconds(119));
      Assert.False(signIn.IsCompleted);
      _clock.Advance(TimeSpan.FromSeconds(1));

      var error = await Assert.ThrowsAsync<TimeoutException>(() => signIn);
      Assert.Equal("Jira Authentication Listener did not receive a response in given time", error.Message);
      AssertPortIsFree();
    }

    [Fact]
    [Case("T2.1-3")]
    public async Task StopsWhenTheUserCancels() {
      Task<JiraCredentials> signIn = _signIn.SignInAsync(_cancel.Token);
      await _browser.OpenedUrl;
      await _cancel.CancelAsync();

      var error = await Assert.ThrowsAsync<OperationCanceledException>(() => signIn);
      Assert.Equal("Canceled by user", error.Message);
      AssertPortIsFree();
    }

    [Fact]
    [Case("T2.1-4")]
    public async Task AnswersACallbackWithAnErrorWith404() {
      _stub.On(HttpMethod.Post, "/oauth/token").Reply(400, """{"error":"invalid_request"}""");
      Task<JiraCredentials> signIn = _signIn.SignInAsync(_cancel.Token);
      using HttpResponseMessage page = await _browser.OpenCallbackAsync("error=access_denied");

      Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
      Assert.Contains(
          "access_denied", await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
      await Assert.ThrowsAsync<JiraApiException>(() => signIn);
      AssertPortIsFree();
    }

    private void AssertPortIsFree() {
      using var listener = new HttpListener();
      listener.Prefixes.Add(_redirectUri);
      listener.Start();
    }
  }
}
