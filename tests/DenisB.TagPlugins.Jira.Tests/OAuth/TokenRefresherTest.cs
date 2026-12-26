using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.OAuth {
  /// <summary>Tests of the token refresh of an import and of a push.</summary>
  public sealed class TokenRefresherTest : IDisposable {
    private const string _refusal =
        """{"error":"unauthorized_client","error_description":"Unknown or invalid refresh token."}""";

    private readonly PushStub _push = new();
    private readonly CloudStub _cloud;
    private readonly JiraTagSourceInstance _import;
    private readonly TestSaveWorkDialogs _dialogs = new();

    public TokenRefresherTest() {
      _cloud = _push.Cloud;
      _import = new JiraTagSourceInstance(
          new TaskImport(_cloud.ClientFactory, _cloud.Log.CreateLogger<TaskImport>()),
          _cloud.Log.CreateLogger<JiraTagSourceInstance>(),
          _push.Connection.Settings);
      _import.Initialize(_push.Connection.Id, new TestTagSourceCache());
      _cloud.Http.On(HttpMethod.Post, PushStub.SearchPath, request => !IsPush(request))
          .Reply(200, PushStub.CreatePage(null));
      _push.Tag("9:00", "9:30", null, "#PAY-1");
    }

    private IReadOnlyList<RecordedRequest> _refreshes => _cloud.Http.RequestsTo(HttpMethod.Post, "/oauth/token");

    private JiraCredentials _stored => _cloud.Connections.Get(_push.Connection.Id).Settings.GetCredentials();

    private static string _message => new SignInRequiredException().Message;

    public void Dispose() {
      _import.Dispose();
      _push.Dispose();
    }

    [Theory]
    [Case("T2.2-7")]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(499)]
    public async Task AsksForASignInAfterARefusal(int status) {
      _cloud.Http.On(HttpMethod.Post, "/oauth/token").Reply(status, _refusal);
      ExpireToken();

      await Assert.ThrowsAsync<SignInRequiredException>(ImportAsync);
      string line = Assert.Single(_cloud.Log.GetLines(LogLevel.Error));
      Assert.StartsWith(_message, line);
      Assert.Contains($"POST /oauth/token: StatusCode: {status}", line);
      await SaveAsync();

      Assert.Equal(_message, Assert.Single(_dialogs.Errors).Message);
      Assert.Empty(_dialogs.Reports);
      Assert.False(_cloud.Browser.OpenedUrl.IsCompleted);
    }

    [Fact]
    [Case("T2.2-7")]
    public async Task AsksForASignInWithoutARefreshToken() {
      _cloud.Connections.Update(_push.Connection.Id, settings => settings with { RefreshToken = null });
      ExpireToken();

      await Assert.ThrowsAsync<SignInRequiredException>(ImportAsync);
      await Assert.ThrowsAsync<SignInRequiredException>(ImportAsync);
      Assert.StartsWith(_message, Assert.Single(_cloud.Log.GetLines(LogLevel.Error)));
      Assert.Empty(_cloud.Http.Requests);
      Assert.False(_cloud.Browser.OpenedUrl.IsCompleted);
    }

    [Theory]
    [Case("T2.2-8")]
    [InlineData(200)]
    [InlineData(403)]
    [InlineData(503)]
    public async Task SharesOneRefresh(int status) {
      var hold = new StubHold();
      _cloud.Http.On(HttpMethod.Post, "/oauth/token").ReplyHeld(
          hold,
          status,
          status == 200
              ? """{"access_token":"new-access","refresh_token":"new-refresh","expires_in":3600}"""
              : _refusal);
      ExpireToken();

      Task import = ImportAsync();
      await hold.Arrived;
      Task push = SaveAsync();
      await Task.Delay(50, TestContext.Current.CancellationToken);
      hold.Release();
      Exception? error = await Record.ExceptionAsync(() => import);
      await push;

      Assert.Single(_refreshes);
      if (status == 200) {
        Assert.Null(error);
        Assert.Single(_dialogs.Reports);
        Assert.All(
            _cloud.Http.Requests.Where(request => request.Path != "/oauth/token"),
            request => Assert.Equal("Bearer new-access", request.Headers["Authorization"]));
      } else {
        Assert.Same(error, Assert.Single(_dialogs.Errors));
      }
    }

    [Fact]
    [Case("T2.2-8")]
    public async Task ARequestWithAReplacedTokenTakesTheNewOne() {
      var source = new StoredCredentials(_cloud.Connections, _push.Connection.Id);
      JiraCredentials old = source.Get();
      await _cloud.TokenRefresher.RefreshAsync(source, old, CancellationToken.None);
      Assert.Equal(_stored, await _cloud.TokenRefresher.RefreshAsync(source, old, CancellationToken.None));
      Assert.Single(_refreshes);
    }

    [Fact]
    [Case("T2.2-9")]
    public async Task ARefreshIsTheTokenRequestAlone() {
      JiraCredentials old = _stored;
      ExpireToken();
      await ImportAsync();
      Assert.Equal(
          ["POST /oauth/token", "POST " + PushStub.SearchPath],
          _cloud.Http.Requests.Select(request => request.ToString()));
      Assert.Equal(
          old with {
            AccessToken = "new-access",
            RefreshToken = "new-refresh",
            ExpiresAt = _cloud.Clock.GetUtcNow().UtcDateTime.AddHours(1),
          },
          _stored);
    }

    [Fact]
    public async Task ACanceledRequestDoesNotLoseTheNewTokens() {
      var hold = new StubHold();
      _cloud.Http.On(HttpMethod.Post, "/oauth/token").ReplyHeld(
          hold, 200, """{"access_token":"new-access","refresh_token":"new-refresh","expires_in":3600}""");
      var source = new StoredCredentials(_cloud.Connections, _push.Connection.Id);
      using var cancel = new CancellationTokenSource();
      Task refresh = _cloud.TokenRefresher.RefreshAsync(source, source.Get(), cancel.Token);
      await hold.Arrived;
      await cancel.CancelAsync();
      await Assert.ThrowsAnyAsync<OperationCanceledException>(() => refresh);

      Task second = _cloud.TokenRefresher.RefreshAsync(source, source.Get(), CancellationToken.None);
      hold.Release();
      await second;
      Assert.Equal("new-refresh", _stored.RefreshToken);
      Assert.Single(_refreshes);
    }

    [Theory]
    [Case("T2.2-11")]
    [InlineData(408)]
    [InlineData(429)]
    [InlineData(503)]
    public async Task TriesAgainAfterATemporaryError(int status) {
      _cloud.Http.On(HttpMethod.Post, "/oauth/token")
          .Reply(status, "later")
          .Reply(200, """{"access_token":"new-access","refresh_token":"new-refresh","expires_in":3600}""");
      ExpireToken();
      JiraCredentials old = _stored;

      await Assert.ThrowsAsync<JiraApiException>(ImportAsync);
      Assert.Contains("POST /oauth/token", Assert.Single(_cloud.Log.GetLines(LogLevel.Error)));
      Assert.Equal(old, _stored);
      await ImportAsync();
      Assert.Equal(2, _refreshes.Count);
      Assert.Equal("new-access", _stored.AccessToken);
      Assert.False(_cloud.Browser.OpenedUrl.IsCompleted);
    }

    [Theory]
    [Case("T2.2-12")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARefusalDuringTheWritesFailsTheOtherRows(bool isDue) {
      _push.Tag("10:00", "10:30", null, "#PAY-2").Tag("11:00", "11:30", null, "#PAY-3");
      _cloud.Http.On(HttpMethod.Post, "/oauth/token").Reply(403, _refusal);
      if (!isDue) {
        // Jira refuses the access token before it expires.
        _cloud.Http.On(HttpMethod.Post, PushStub.GetWorklogPath("PAY-2")).Reply(401);
      }
      var hold = new StubHold();
      _cloud.Http.On(HttpMethod.Post, PushStub.GetWorklogPath("PAY-1")).ReplyHeld(hold, 201, "{}");
      Task save = SaveAsync();
      await hold.Arrived;
      if (isDue) {
        ExpireToken();
      }
      hold.Release();
      await save;

      PushReport report = Assert.Single(_dialogs.Reports);
      Assert.Equal([null, _message, _message], report.Rows.Select(row => row.Error?.Message));
      Assert.All(report.Rows, row => Assert.Equal(PushAction.Add, row.Action));
      Assert.Equal(isDue ? 0 : 1, _cloud.Http.RequestsTo(HttpMethod.Post, PushStub.GetWorklogPath("PAY-2")).Count);
      Assert.Empty(_cloud.Http.RequestsTo(HttpMethod.Post, PushStub.GetWorklogPath("PAY-3")));
      Assert.Single(_refreshes);
    }

    [Fact]
    [Case("T2.2-13")]
    public async Task SendsNothingBetweenARefusalAndTheNextSignIn() {
      _cloud.Http.On(HttpMethod.Post, "/oauth/token").Reply(400, _refusal);
      ExpireToken();
      JiraCredentials old = _stored;
      for (int i = 0; i < 3; i++) {
        await Assert.ThrowsAsync<SignInRequiredException>(ImportAsync);
      }
      await SaveAsync();
      Assert.Single(_dialogs.Errors);
      Assert.Single(_cloud.Http.Requests);
      Assert.Single(_cloud.Log.GetLines(LogLevel.Error));
      Assert.Equal(old, _stored);

      _cloud.Connections.Update(
          _push.Connection.Id,
          settings => settings.WithCredentials(old with {
            AccessToken = "signed-in",
            RefreshToken = "next-refresh",
            ExpiresAt = _cloud.Clock.GetUtcNow().UtcDateTime.AddHours(1),
          }));
      await ImportAsync();
      Assert.Equal("Bearer signed-in", _cloud.Http.Requests[^1].Headers["Authorization"]);
    }

    private static bool IsPush(RecordedRequest request) {
      return PushStub.IsKeyLookup(request) || PushStub.IsWorklogSearch(request);
    }

    private void ExpireToken() => _cloud.Clock.Advance(TimeSpan.FromHours(1));

    private Task ImportAsync() => Task.Run(_import.RefreshAndStartTimer);

    private Task SaveAsync() {
      var dialog = new SaveWorkViewModel(
          _cloud.Connections,
          _push.Push,
          new TestDayView { Day = PushStub.Day },
          _dialogs,
          _cloud.Clock,
          _cloud.Log.CreateLogger<SaveWorkViewModel>());
      return dialog.SaveAsync();
    }
  }
}
