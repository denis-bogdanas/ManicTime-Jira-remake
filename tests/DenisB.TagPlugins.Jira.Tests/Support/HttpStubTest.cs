using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Checks what a test can do with <see cref="HttpStub"/>.</summary>
  public sealed class HttpStubTest : IDisposable {
    private readonly HttpStub _stub = new();
    private readonly TestHttpSender _sender = new();

    public void Dispose() {
      _sender.Dispose();
      _stub.Dispose();
    }

    [Fact]
    public async Task RecordsTheRequestAndSendsTheScriptedAnswer() {
      _stub.On(HttpMethod.Post, "/rest/api/3/search/jql")
          .Reply(401, "{\"message\":\"no\"}", new Dictionary<string, string> { ["X-Sample"] = "yes" });
      using var request = new HttpRequestMessage(HttpMethod.Post, _stub.Url + "/rest/api/3/search/jql?expand=a%20b") {
        Content = new StringContent("{\"jql\":\"project = TEST\"}"),
      };
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "sample");

      using HttpResponseMessage response = await SendAsync(request);

      Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
      Assert.Equal("yes", Assert.Single(response.Headers.GetValues("X-Sample")));
      Assert.Equal("{\"message\":\"no\"}", await ReadAsync(response));
      RecordedRequest recorded = Assert.Single(_stub.Requests);
      Assert.Equal("POST", recorded.Method);
      Assert.Equal("/rest/api/3/search/jql", recorded.Path);
      Assert.Equal("a b", recorded.Query["expand"]);
      Assert.Equal("Bearer sample", recorded.Headers["authorization"]);
      Assert.Equal("project = TEST", (string?)recorded.Json["jql"]);
    }

    [Fact]
    public async Task SendsTheAnswersOfOnePathInOrderAndRepeatsTheLast() {
      _stub.On(HttpMethod.Get, "/myself").Reply(401).Reply(200, "ok");

      Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/myself")).StatusCode);
      Assert.Equal(HttpStatusCode.OK, (await GetAsync("/myself")).StatusCode);
      Assert.Equal("ok", await ReadAsync(await GetAsync("/myself")));
      Assert.Equal(3, _stub.RequestsTo(HttpMethod.Get, "/myself").Count);
    }

    [Fact]
    public async Task ClosesTheConnectionWithoutAnAnswer() {
      _stub.On(HttpMethod.Get, "/myself").CloseConnection();

      await Assert.ThrowsAsync<HttpRequestException>(() => GetAsync("/myself"));
    }

    [Fact]
    public async Task HoldsAnAnswerUntilTheTestReleasesIt() {
      var hold = new StubHold();
      _stub.On(HttpMethod.Get, "/myself").ReplyHeld(hold, 200, "late");

      Task<HttpResponseMessage> pending = GetAsync("/myself");
      await hold.Arrived;
      Assert.False(pending.IsCompleted);
      hold.Release();

      Assert.Equal("late", await ReadAsync(await pending));
    }

    [Fact]
    public async Task AnswersARequestWithoutARouteWith501() {
      Assert.Equal(HttpStatusCode.NotImplemented, (await GetAsync("/unknown")).StatusCode);
    }

    private static Task<string> ReadAsync(HttpResponseMessage response) {
      return response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private Task<HttpResponseMessage> GetAsync(string path) {
      return SendAsync(new HttpRequestMessage(HttpMethod.Get, _stub.Url + path));
    }

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) {
      return _sender.SendAsync(request, TestContext.Current.CancellationToken);
    }
  }
}
