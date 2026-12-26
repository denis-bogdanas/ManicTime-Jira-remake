using System;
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
      (await _cloud.Browser.OpenCallbackAsync("code=the-code")).Dispose();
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
  }
}
