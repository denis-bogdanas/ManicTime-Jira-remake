using System;
using System.Buffers.Text;
using System.Collections.Specialized;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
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
      Task<UserGrant> signIn = _cloud.SignIn.AuthorizeAsync(_cancel.Token);
      NameValueCollection authorize = await _cloud.Browser.GetParametersAsync();
      using HttpResponseMessage page = await _cloud.Browser.OpenCallbackAsync(
          "code=the-code&state=" + authorize["state"]);
      UserGrant grant = await signIn;
      JiraCredentials credentials = await _cloud.SignIn.OpenSiteAsync(
          grant, Assert.Single(grant.Sites), _cancel.Token);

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
              "cloud-1",
              "https://one.example.com",
              "account-1",
              "new-access",
              "new-refresh",
              CloudStub.Start.UtcDateTime.AddHours(1)),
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
    [Case("T2.1-5")]
    public async Task ProtectsTheCodeWithPkceAndAState() {
      NameValueCollection first = await RunAsync();
      using var otherCloud = new CloudStub();
      Task<UserGrant> other = otherCloud.SignIn.AuthorizeAsync(_cancel.Token);
      NameValueCollection second = await otherCloud.Browser.GetParametersAsync();
      await otherCloud.Browser.ApproveAsync();
      await other;

      Assert.NotEqual(first["state"], second["state"]);
      Assert.NotEqual(first["code_challenge"], second["code_challenge"]);
      Assert.Equal("S256", first["code_challenge_method"]);
      JsonNode body = _cloud.Http.Requests[0].Json;
      byte[] hash = SHA256.HashData(Encoding.ASCII.GetBytes((string)body["code_verifier"]!));
      Assert.Equal(first["code_challenge"], Base64Url.EncodeToString(hash));
      Assert.Equal(first["redirect_uri"], (string?)body["redirect_uri"]);

      async Task<NameValueCollection> RunAsync() {
        Task<UserGrant> signIn = _cloud.SignIn.AuthorizeAsync(_cancel.Token);
        NameValueCollection authorize = await _cloud.Browser.GetParametersAsync();
        await _cloud.Browser.ApproveAsync();
        await signIn;
        return authorize;
      }
    }

    [Fact]
    [Case("T2.1-2")]
    public async Task FailsAfterTwoMinutesWithoutACallback() {
      Task<UserGrant> signIn = _cloud.SignIn.AuthorizeAsync(_cancel.Token);
      await _cloud.Browser.OpenedUrl;
      _cloud.Clock.Advance(TimeSpan.FromSeconds(119));
      Assert.False(signIn.IsCompleted);
      _cloud.Clock.Advance(TimeSpan.FromSeconds(1));

      var error = await Assert.ThrowsAsync<TimeoutException>(() => signIn);
      Assert.Equal("Jira Authentication Listener did not receive a response in given time", error.Message);
      Occupy(0).Close();
    }

    [Fact]
    [Case("T2.1-3")]
    public async Task StopsWhenTheUserCancels() {
      Task<UserGrant> signIn = _cloud.SignIn.AuthorizeAsync(_cancel.Token);
      await _cloud.Browser.OpenedUrl;
      await _cancel.CancelAsync();

      var error = await Assert.ThrowsAsync<OperationCanceledException>(() => signIn);
      Assert.Equal("Canceled by user", error.Message);
      Occupy(0).Close();
    }

    [Fact]
    [Case("T2.1-4")]
    public async Task EndsTheSignInWhenTheCallbackCarriesAnError() {
      Task<UserGrant> signIn = _cloud.SignIn.AuthorizeAsync(_cancel.Token);
      string? state = (await _cloud.Browser.GetParametersAsync())["state"];
      using HttpResponseMessage page = await _cloud.Browser.OpenCallbackAsync(
          $"code=x&error=access_denied&error_description=%3Cb%3Eno%3C%2Fb%3E&state={state}");

      Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
      Assert.Contains(
          "access_denied: &lt;b&gt;no&lt;/b&gt;",
          await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
      var error = await Assert.ThrowsAsync<SignInRefusedException>(() => signIn);
      Assert.Equal("access_denied: <b>no</b>", error.Message);
      Assert.Empty(_cloud.Http.Requests);
      Occupy(0).Close();
    }

    [Theory]
    [Case("T2.1-6")]
    [Case("T2.1-10")]
    [InlineData("")]
    [InlineData("code=foreign&state=foreign")]
    [InlineData("code=foreign")]
    [InlineData("error=access_denied")]
    public async Task GoesOnWaitingAfterAnyOtherRequest(string query) {
      Task<UserGrant> signIn = _cloud.SignIn.AuthorizeAsync(_cancel.Token);
      using HttpResponseMessage page = await _cloud.Browser.OpenCallbackAsync(query);
      Assert.Equal(HttpStatusCode.BadRequest, page.StatusCode);
      Assert.False(signIn.IsCompleted);
      Assert.Empty(_cloud.Http.Requests);

      await _cloud.Browser.ApproveAsync();
      await signIn;
      Assert.Equal("the-code", (string?)_cloud.Http.Requests[0].Json["code"]);
    }

    [Fact]
    [Case("T2.1-11")]
    public async Task ReportsAnAccountWithoutAJiraSite() {
      _cloud.Http.On(HttpMethod.Get, "/oauth/token/accessible-resources").Reply(200, "[]");
      Task<UserGrant> signIn = _cloud.SignIn.AuthorizeAsync(_cancel.Token);
      await _cloud.Browser.ApproveAsync();

      var error = await Assert.ThrowsAsync<SignInRefusedException>(() => signIn);
      Assert.Equal("Your account has access to no Jira site.", error.Message);
    }

    [Fact]
    [Case("T2.1-8")]
    public async Task TakesTheSecondPortWhenTheFirstIsTaken() {
      using HttpListener other = Occupy(0);
      Task<UserGrant> signIn = _cloud.SignIn.AuthorizeAsync(_cancel.Token);
      NameValueCollection authorize = await _cloud.Browser.GetParametersAsync();
      await _cloud.Browser.ApproveAsync();
      await signIn;

      Assert.Equal($"http://localhost:{_cloud.App.CallbackPorts[1]}/jiracallback/", authorize["redirect_uri"]);
      Assert.Equal(authorize["redirect_uri"], (string?)_cloud.Http.Requests[0].Json["redirect_uri"]);
      Occupy(1).Close();
    }

    [Fact]
    [Case("T2.1-9")]
    [Case("T2.1-12")]
    public async Task FailsBeforeTheBrowserOpensWhenEveryPortIsTaken() {
      using HttpListener first = Occupy(0);
      using HttpListener second = Occupy(1);

      await Assert.ThrowsAsync<InvalidOperationException>(() => _cloud.SignIn.AuthorizeAsync(_cancel.Token));
      Assert.False(_cloud.Browser.OpenedUrl.IsCompleted);
    }

    /// <summary>Listens on a callback port of the app. That fails when the port is taken.</summary>
    private HttpListener Occupy(int index) {
      var listener = new HttpListener();
      listener.Prefixes.Add($"http://localhost:{_cloud.App.CallbackPorts[index]}/jiracallback/");
      listener.Start();
      return listener;
    }
  }
}
