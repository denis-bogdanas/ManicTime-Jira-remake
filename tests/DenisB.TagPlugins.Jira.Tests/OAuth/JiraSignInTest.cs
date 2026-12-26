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
  /// <summary>Tests of the sign-in.</summary>
  public sealed class JiraSignInTest : IDisposable {
    private readonly CloudStub _cloud = new();
    private readonly CancellationTokenSource _cancel = new();

    private string _redirectUri => $"http://localhost:{_cloud.App.CallbackPorts[0]}/jiracallback/";

    public void Dispose() {
      _cancel.Dispose();
      _cloud.Dispose();
    }

    [Fact]
    [Case("T2.1-1")]
    public async Task ExchangesTheCodeAndReturnsTheCredentials() {
      Task<JiraCredentials> signIn = _cloud.SignIn.SignInAsync(_cancel.Token);
      NameValueCollection authorize = await _cloud.Browser.GetParametersAsync();
      using HttpResponseMessage page = await _cloud.Browser.OpenCallbackAsync("code=the-code");
      JiraCredentials credentials = await signIn;

      Assert.StartsWith(_cloud.Http.Url + "/authorize?", await _cloud.Browser.OpenedUrl);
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
          new JiraCredentials(
              "cloud-1", "account-1", "new-access", "new-refresh", CloudStub.Start.UtcDateTime.AddHours(1)),
          credentials);
      Assert.Equal(
          ["POST /oauth/token", "GET /oauth/token/accessible-resources", "GET /ex/jira/cloud-1/rest/api/2/myself"],
          Array.ConvertAll([.. _cloud.Http.Requests], request => request.ToString()));
      JsonNode body = _cloud.Http.Requests[0].Json;
      Assert.Equal("authorization_code", (string?)body["grant_type"]);
      Assert.Equal("client", (string?)body["client_id"]);
      Assert.Equal("secret", (string?)body["client_secret"]);
      Assert.Equal("the-code", (string?)body["code"]);
      Assert.Equal("Bearer new-access", _cloud.Http.Requests[1].Headers["Authorization"]);
      Assert.Equal("Bearer new-access", _cloud.Http.Requests[2].Headers["Authorization"]);
    }

    [Fact]
    [Case("T2.1-2")]
    public async Task FailsAfterTwoMinutesWithoutACallback() {
      Task<JiraCredentials> signIn = _cloud.SignIn.SignInAsync(_cancel.Token);
      await _cloud.Browser.OpenedUrl;
      _cloud.Clock.Advance(TimeSpan.FromSeconds(119));
      Assert.False(signIn.IsCompleted);
      _cloud.Clock.Advance(TimeSpan.FromSeconds(1));

      var error = await Assert.ThrowsAsync<TimeoutException>(() => signIn);
      Assert.Equal("Jira Authentication Listener did not receive a response in given time", error.Message);
      AssertPortIsFree();
    }

    [Fact]
    [Case("T2.1-3")]
    public async Task StopsWhenTheUserCancels() {
      Task<JiraCredentials> signIn = _cloud.SignIn.SignInAsync(_cancel.Token);
      await _cloud.Browser.OpenedUrl;
      await _cancel.CancelAsync();

      var error = await Assert.ThrowsAsync<OperationCanceledException>(() => signIn);
      Assert.Equal("Canceled by user", error.Message);
      AssertPortIsFree();
    }

    [Fact]
    [Case("T2.1-4")]
    public async Task AnswersACallbackWithAnErrorWith404() {
      _cloud.Http.On(HttpMethod.Post, "/oauth/token").Reply(400, """{"error":"invalid_request"}""");
      Task<JiraCredentials> signIn = _cloud.SignIn.SignInAsync(_cancel.Token);
      using HttpResponseMessage page = await _cloud.Browser.OpenCallbackAsync("error=access_denied");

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
