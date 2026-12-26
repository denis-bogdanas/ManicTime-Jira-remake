using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Client {
  /// <summary>Tests of the requests of a stored connection, with the refresh of its token.</summary>
  public sealed class JiraRequestSenderTest : IDisposable {
    private const string _path = CloudStub.Site + "/rest/api/2/status";

    private readonly CloudStub _cloud = new();
    private readonly JiraConnection _connection;

    public JiraRequestSenderTest() {
      _connection = _cloud.Store.Add(
          "Jira", new JiraTagSourceSettings { TempoToken = "tempo" }.WithCredentials(CloudStub.Credentials));
      _cloud.Http.On(HttpMethod.Get, _path).Reply(200, "[]");
    }

    private JiraCredentials _stored => _cloud.Connections.Get(_connection.Id).Settings.GetCredentials();

    public void Dispose() => _cloud.Dispose();

    [Fact]
    [Case("T2.2-1")]
    public async Task SendsTheRequestToTheSiteWithTheToken() {
      _cloud.Http.On(HttpMethod.Post, _path).Reply(201, "done");

      string answer = await _cloud.RequestSender.SendAsync(
          new StoredCredentials(_cloud.Connections, _connection.Id),
          HttpMethod.Post,
          "/rest/api/2/status?a=b",
          new { Text = "x", Nothing = (string?)null },
          CancellationToken.None);

      Assert.Equal("done", answer);
      RecordedRequest request = Assert.Single(_cloud.Http.Requests);
      Assert.Equal("POST " + _path, request.ToString());
      Assert.Equal("b", request.Query["a"]);
      Assert.Equal("""{"text":"x"}""", request.Body);
      Assert.Equal("Bearer stored-access", request.Headers["Authorization"]);
      Assert.Equal("application/json; charset=utf-8", request.Headers["Content-Type"]);
      Assert.DoesNotContain("User-Agent", request.Headers.Keys);
    }

    [Fact]
    [Case("T2.2-2")]
    public async Task RefreshesATokenThatExpiresWithinFiveMinutes() {
      _cloud.Clock.Advance(TimeSpan.FromMinutes(25));
      await SendAsync();
      Assert.Single(_cloud.Http.Requests);

      _cloud.Clock.Advance(TimeSpan.FromSeconds(1));
      await SendAsync();

      RecordedRequest refresh = _cloud.Http.Requests[1];
      Assert.Equal("POST /oauth/token", refresh.ToString());
      Assert.Equal("refresh_token", (string?)refresh.Json["grant_type"]);
      Assert.Equal("client", (string?)refresh.Json["client_id"]);
      Assert.Equal("secret", (string?)refresh.Json["client_secret"]);
      Assert.Equal("stored-refresh", (string?)refresh.Json["refresh_token"]);
      Assert.Equal("Bearer new-access", _cloud.Http.Requests[^1].Headers["Authorization"]);
      Assert.Equal(
          new JiraCredentials(
              "cloud-1",
              "https://one.example.com",
              "account-1",
              "new-access",
              "new-refresh",
              CloudStub.Start.UtcDateTime.AddMinutes(85).AddSeconds(1)),
          _stored);
      Assert.Equal("tempo", _cloud.Connections.Get(_connection.Id).Settings.TempoToken);
    }

    [Fact]
    public async Task KeepsTheRefreshTokenWhenTheAnswerHoldsNone() {
      _cloud.Http.On(HttpMethod.Post, "/oauth/token").Reply(200, """{"access_token":"new-access","expires_in":3600}""");
      _cloud.Clock.Advance(TimeSpan.FromHours(1));
      await SendAsync();
      Assert.Equal("stored-refresh", _stored.RefreshToken);
    }

    [Fact]
    [Case("T2.2-3")]
    public async Task RefreshesTheTokenAndRepeatsTheRequestAfterA401() {
      _cloud.Http.On(HttpMethod.Get, _path).Reply(401).Reply(200, "[1]");

      Assert.Equal("[1]", await SendAsync());

      IReadOnlyList<RecordedRequest> requests = _cloud.Http.RequestsTo(HttpMethod.Get, _path);
      Assert.Equal(
          ["Bearer stored-access", "Bearer new-access"], requests.Select(request => request.Headers["Authorization"]));
      Assert.Single(_cloud.Http.RequestsTo(HttpMethod.Post, "/oauth/token"));
      Assert.Equal("new-access", _stored.AccessToken);
    }

    [Fact]
    public async Task RepeatsTheRequestOnlyOnce() {
      _cloud.Http.On(HttpMethod.Get, _path).Reply(401, "no");

      var error = await Assert.ThrowsAsync<JiraApiException>(SendAsync);
      Assert.Equal("GET /rest/api/2/status: StatusCode: 401, Content: no", error.Message);
      Assert.Equal(2, _cloud.Http.RequestsTo(HttpMethod.Get, _path).Count);
      Assert.Single(_cloud.Http.RequestsTo(HttpMethod.Post, "/oauth/token"));
    }

    [Fact]
    public async Task SignsInWhenTheAuthorizationHasExpired() {
      _cloud.Http.On(HttpMethod.Post, "/oauth/token")
          .Reply(403, """{"error":"authorization_expired"}""")
          .Reply(200, """{"access_token":"signed-in","refresh_token":"new-refresh","expires_in":3600}""");
      _cloud.Clock.Advance(TimeSpan.FromHours(1));

      Task<string> answer = SendAsync();
      await _cloud.Browser.ApproveAsync();
      await answer;

      Assert.Equal("signed-in", _stored.AccessToken);
      Assert.Equal("Bearer signed-in", _cloud.Http.Requests[^1].Headers["Authorization"]);
    }

    [Fact]
    public async Task SignsInWhenNoRefreshTokenIsStored() {
      _cloud.Connections.Update(_connection.Id, settings => settings with { RefreshToken = null });
      _cloud.Clock.Advance(TimeSpan.FromHours(1));

      Task<string> answer = SendAsync();
      await _cloud.Browser.ApproveAsync();
      await answer;

      Assert.Equal("authorization_code", (string?)_cloud.Http.Requests[0].Json["grant_type"]);
      Assert.Equal("new-access", _stored.AccessToken);
    }

    [Fact]
    [Case("T2.2-5")]
    public async Task ReportsTheStatusAndTheBodyOfAFailedRequest() {
      _cloud.Http.On(HttpMethod.Get, _path).Reply(500, """{"errorMessages":["broken"]}""");

      var error = await Assert.ThrowsAsync<JiraApiException>(SendAsync);
      Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
      Assert.Equal(
          """GET /rest/api/2/status: StatusCode: 500, Content: {"errorMessages":["broken"]}""", error.Message);
    }

    [Fact]
    public async Task ExplainsALoginThatNeedsACaptcha() {
      _cloud.Http.On(HttpMethod.Get, _path).Reply(
          403, "denied", new Dictionary<string, string> { ["X-Seraph-LoginReason"] = "AUTHENTICATION_DENIED" });

      var error = await Assert.ThrowsAsync<JiraApiException>(SendAsync);
      Assert.Equal(
          "GET /rest/api/2/status: StatusCode: 403, Content: JIRA's CAPTCHA feature has been triggered. "
              + "Please login in JIRA application to confirm CAPTCHA.",
          error.Message);
    }

    private Task<string> SendAsync() {
      return _cloud.RequestSender.SendAsync(
          new StoredCredentials(_cloud.Connections, _connection.Id),
          HttpMethod.Get,
          "/rest/api/2/status",
          body: null,
          CancellationToken.None);
    }
  }
}
