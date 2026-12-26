using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Settings {
  /// <summary>Tests of the settings window.</summary>
  public sealed class JiraSettingsViewModelTest : IDisposable {
    private readonly CloudStub _cloud = new();
    private readonly JiraSettingsViewModel _viewModel;

    public JiraSettingsViewModelTest() {
      _viewModel = new JiraSettingsViewModel(_cloud.SignIn);
    }

    public void Dispose() => _cloud.Dispose();

    [Fact]
    [Case("T2.1-1")]
    public async Task OkStoresTheTokensTheCloudIdAndTheAccountId() {
      _viewModel.Initialize(null);
      Assert.False(await _viewModel.BeforeOk());

      Task connect = _viewModel.ConnectAsync();
      Assert.True(_viewModel.IsRefreshing);
      Assert.False(await _viewModel.BeforeOk());
      await _cloud.Browser.ApproveAsync();
      await connect;

      Assert.Null(_viewModel.Error);
      Assert.False(_viewModel.IsRefreshing);
      Assert.True(await _viewModel.BeforeOk());
      await _viewModel.OnOk();
      Assert.Equal(
          new JiraTagSourceSettings {
            AccessToken = "new-access",
            RefreshToken = "new-refresh",
            ExpiresAt = CloudStub.Start.UtcDateTime.AddHours(1),
            CloudId = "cloud-1",
            Username = "account-1",
          },
          _viewModel.Settings);
    }

    [Fact]
    [Case("T2.1-7")]
    public async Task LetsTheUserChooseBetweenSites() {
      _cloud.Http.On(HttpMethod.Get, "/oauth/token/accessible-resources").Reply(200, """
          [{"id":"cloud-1","name":"One","url":"https://one.example.com"},
          {"id":"cloud-2","name":"Two","url":"https://two.example.com"}]
          """);
      _cloud.Http.On(HttpMethod.Get, "/ex/jira/cloud-2/rest/api/2/myself").Reply(200, """{"accountId":"account-2"}""");
      _viewModel.Initialize(null);
      Task connect = _viewModel.ConnectAsync();
      await _cloud.Browser.ApproveAsync();
      await WaitUntilAsync(() => _viewModel.IsChoosingSite && !_viewModel.IsRefreshing);

      Assert.Equal(["One", "Two"], _viewModel.Sites.Select(site => site.Name));
      Assert.False(_viewModel.UseSiteCommand.CanExecute);
      Assert.False(_viewModel.ConnectCommand.CanExecute);
      Assert.False(await _viewModel.BeforeOk());
      _viewModel.SelectedSite = _viewModel.Sites[1];
      Assert.True(_viewModel.UseSiteCommand.CanExecute);
      _viewModel.UseSite();
      await connect;

      Assert.False(_viewModel.IsChoosingSite);
      Assert.True(_viewModel.ConnectCommand.CanExecute);
      await _viewModel.OnOk();
      var settings = (JiraTagSourceSettings)_viewModel.Settings;
      Assert.Equal("cloud-2", settings.CloudId);
      Assert.Equal("account-2", settings.Username);
    }

    [Fact]
    [Case("T2.1-3")]
    public async Task ShowsThatTheUserCanceledTheSignIn() {
      _viewModel.Initialize(null);
      Task connect = _viewModel.ConnectAsync();
      await _cloud.Browser.OpenedUrl;
      _viewModel.OnCancelLongRunningTask();
      await connect;

      Assert.Equal("Canceled by user", _viewModel.Error?.Message);
      Assert.True(_viewModel.ShowConnectionStatus);
      Assert.False(_viewModel.IsRefreshing);
      Assert.False(await _viewModel.BeforeOk());
    }

    private static async Task WaitUntilAsync(Func<bool> condition) {
      while (!condition()) {
        await Task.Delay(5, TestContext.Current.CancellationToken);
      }
    }
  }
}
