using System;
using System.Net.Http;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Settings {
  /// <summary>Tests of the settings window, with a stub in the place of Jira Cloud and of the browser.</summary>
  public sealed class JiraSettingsViewModelTest : IDisposable {
    private static readonly DateTimeOffset _now = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    private readonly HttpStub _stub = new();
    private readonly TestHttpSender _sender = new();
    private readonly TestBrowser _browser = new();
    private readonly JiraSettingsViewModel _viewModel;

    public JiraSettingsViewModelTest() {
      var clock = new TestTimeProvider(_now);
      var app = new OAuthApp("client", "secret", [HttpStub.FindFreePort()]);
      _viewModel = new JiraSettingsViewModel(
          new JiraSignIn(
              app,
              _stub.Endpoints,
              _browser,
              new CallbackListener(app, clock),
              new AccountClient(app, _stub.Endpoints, _sender),
              clock));
      _stub.On(HttpMethod.Post, "/oauth/token")
          .Reply(200, """{"access_token":"access","refresh_token":"refresh","expires_in":3600}""");
      _stub.On(HttpMethod.Get, "/oauth/token/accessible-resources")
          .Reply(200, """[{"id":"cloud-1","name":"One","url":"https://one.example.com"}]""");
      _stub.On(HttpMethod.Get, "/ex/jira/cloud-1/rest/api/2/myself").Reply(200, """{"accountId":"account-1"}""");
    }

    public void Dispose() {
      _browser.Dispose();
      _sender.Dispose();
      _stub.Dispose();
    }

    [Fact]
    [Case("T2.1-1")]
    public async Task OkStoresTheTokensTheCloudIdAndTheAccountId() {
      _viewModel.Initialize(null);
      Assert.False(await _viewModel.BeforeOk());

      Task connect = _viewModel.ConnectAsync();
      Assert.True(_viewModel.IsRefreshing);
      Assert.False(await _viewModel.BeforeOk());
      (await _browser.OpenCallbackAsync("code=the-code")).Dispose();
      await connect;

      Assert.Null(_viewModel.Error);
      Assert.False(_viewModel.IsRefreshing);
      Assert.True(await _viewModel.BeforeOk());
      await _viewModel.OnOk();
      Assert.Equal(
          new JiraTagSourceSettings {
            AccessToken = "access",
            RefreshToken = "refresh",
            ExpiresAt = _now.UtcDateTime.AddHours(1),
            CloudId = "cloud-1",
            Username = "account-1",
          },
          _viewModel.Settings);
    }

    [Fact]
    [Case("T2.1-3")]
    public async Task ShowsThatTheUserCanceledTheSignIn() {
      _viewModel.Initialize(null);
      Task connect = _viewModel.ConnectAsync();
      await _browser.OpenedUrl;
      _viewModel.OnCancelLongRunningTask();
      await connect;

      Assert.Equal("Canceled by user", _viewModel.Error?.Message);
      Assert.True(_viewModel.ShowConnectionStatus);
      Assert.False(_viewModel.IsRefreshing);
      Assert.False(await _viewModel.BeforeOk());
    }
  }
}
