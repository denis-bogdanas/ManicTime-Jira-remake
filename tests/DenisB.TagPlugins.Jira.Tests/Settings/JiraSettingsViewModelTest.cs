using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Settings {
  /// <summary>Tests of the settings window.</summary>
  public sealed class JiraSettingsViewModelTest : IDisposable {
    private const string _countPath = CloudStub.Site + "/rest/api/3/search/approximate-count";

    private static readonly JiraTagSourceSettings _stored =
        new JiraTagSourceSettings().WithCredentials(CloudStub.Credentials);

    private readonly CloudStub _cloud = new();
    private readonly JiraSettingsViewModel _viewModel;

    public JiraSettingsViewModelTest() {
      _viewModel = new JiraSettingsViewModel(
          _cloud.SignIn,
          _cloud.ClientFactory,
          _cloud.Connections,
          new ImportFilterViewModel(_cloud.Log.CreateLogger<ImportFilterViewModel>()),
          _cloud.Log.CreateLogger<JiraSettingsViewModel>());
    }

    private ImportFilterViewModel _filter => _viewModel.ImportFilter;

    private IEnumerable<string> _countQueries =>
        _cloud.Http.RequestsTo(HttpMethod.Post, _countPath).Select(request => (string)request.Json["jql"]!);

    public void Dispose() => _cloud.Dispose();

    [Fact]
    [Case("T2.1-1")]
    public async Task OkStoresTheTokensTheCloudIdAndTheAccountId() {
      _viewModel.Initialize(null);
      Assert.True(_viewModel.ShowConnectionForm);
      Assert.False(_viewModel.ShowStartingTags);
      Assert.False(await _viewModel.BeforeOk());

      _viewModel.Connect();
      Assert.True(_viewModel.IsRefreshing);
      Assert.False(await _viewModel.BeforeOk());
      await _cloud.Browser.ApproveAsync();
      await _viewModel.Connecting;

      Assert.Null(_viewModel.Error);
      Assert.False(_viewModel.IsRefreshing);
      Assert.True(_viewModel.IsLoaded);
      Assert.True(_viewModel.ShowStartingTags);
      JiraTagSourceSettings settings = await ConfirmAsync();
      Assert.Equal(
          new JiraCredentials(
              "cloud-1",
              "https://one.example.com",
              "account-1",
              "new-access",
              "new-refresh",
              CloudStub.Start.UtcDateTime.AddHours(1)),
          settings.GetCredentials());
      Assert.Equal(IssuesAssignedOption.Assigned, settings.IssuesAssignedOption);
    }

    [Fact]
    [Case("T2.1-3")]
    public async Task ShowsThatTheUserCanceledTheSignIn() {
      _viewModel.Initialize(null);
      _viewModel.Connect();
      await _cloud.Browser.OpenedUrl;
      _viewModel.OnCancelLongRunningTask();
      await _viewModel.Connecting;

      Assert.Equal("Canceled by user", _viewModel.Error?.Message);
      Assert.True(_viewModel.ShowError);
      Assert.False(_viewModel.IsRefreshing);
      Assert.False(await _viewModel.BeforeOk());
    }

    [Fact]
    [Case("T8-4")]
    public async Task TurnsTheDetailedLogOnAndOff() {
      _viewModel.Initialize(new JiraTagSourceSettings().WithCredentials(CloudStub.Credentials));
      await _viewModel.Connecting;
      Assert.False(_viewModel.IsDetailedLogEnabled);
      _viewModel.IsDetailedLogEnabled = true;
      JiraTagSourceSettings settings = await ConfirmAsync();
      Assert.True(settings.IsDetailedLogEnabled);

      _viewModel.Initialize(settings);
      await _viewModel.Connecting;
      Assert.True(_viewModel.IsDetailedLogEnabled);
      _viewModel.IsDetailedLogEnabled = false;
      Assert.False((await ConfirmAsync()).IsDetailedLogEnabled);
    }

    [Fact]
    [Case("T2.1-7")]
    public async Task LetsTheUserChooseBetweenSites() {
      _cloud.Http.On(HttpMethod.Get, "/oauth/token/accessible-resources").Reply(200, """
          [{"id":"cloud-0","name":"Other","url":"https://other.example.com"},
          {"id":"cloud-1","name":"One","url":"https://one.example.com"}]
          """);
      _viewModel.Initialize(null);
      _viewModel.Connect();
      await _cloud.Browser.ApproveAsync();
      await WaitUntilAsync(() => _viewModel.IsChoosingSite && !_viewModel.IsRefreshing);

      Assert.Equal(["Other", "One"], _viewModel.Sites.Select(site => site.Name));
      Assert.False(_viewModel.UseSiteCommand.CanExecute);
      Assert.False(_viewModel.ConnectCommand.CanExecute);
      Assert.False(await _viewModel.BeforeOk());
      _viewModel.SelectedSite = _viewModel.Sites[1];
      Assert.True(_viewModel.UseSiteCommand.CanExecute);
      _viewModel.UseSite();
      await _viewModel.Connecting;

      Assert.False(_viewModel.IsChoosingSite);
      Assert.True(_viewModel.ConnectCommand.CanExecute);
      JiraTagSourceSettings settings = await ConfirmAsync();
      Assert.Equal(("cloud-1", "https://one.example.com"), (settings.CloudId, settings.Url));
    }

    [Fact]
    [Case("T3.1-1")]
    public async Task LoadsACompleteConnection() {
      _viewModel.Initialize(_stored);
      Assert.True(_viewModel.IsRefreshing);
      Assert.True(_viewModel.ShowCancelLongRunningTask);
      await _viewModel.Connecting;

      Assert.False(_viewModel.IsRefreshing);
      Assert.False(_viewModel.ShowConnectionForm);
      Assert.Equal(
          [
            "GET /ex/jira/cloud-1/rest/api/2/project",
            "GET /ex/jira/cloud-1/rest/api/2/status",
            "GET /ex/jira/cloud-1/rest/api/2/mypermissions",
            "GET /ex/jira/cloud-1/rest/api/2/mypermissions",
            "GET /ex/jira/cloud-1/rest/api/2/mypermissions",
          ],
          _cloud.Http.Requests.Take(5).Select(request => request.ToString()));
      RecordedRequest check = _cloud.Http.Requests[2];
      Assert.Equal("APP", check.Query["projectKey"]);
      Assert.Equal("BROWSE_PROJECTS", check.Query["permissions"]);

      _viewModel.EditConnection();
      Assert.True(_viewModel.ShowConnectionForm);
      Assert.False(await _viewModel.BeforeOk());
    }

    [Fact]
    public async Task CancelStopsTheLoad() {
      var hold = new StubHold();
      _cloud.Http.On(HttpMethod.Get, CloudStub.Site + "/rest/api/2/project").ReplyHeld(hold, 200, "[]");
      _viewModel.Initialize(_stored);
      await hold.Arrived;
      _viewModel.OnCancelLongRunningTask();
      await _viewModel.Connecting;

      Assert.Equal("Canceled by user", _viewModel.Error?.Message);
      Assert.True(_viewModel.ShowConnectionForm);
    }

    [Fact]
    [Case("T3.1-6")]
    public async Task ShowsTheErrorOfAFailedLoadInTheForm() {
      _cloud.Http.On(HttpMethod.Get, CloudStub.Site + "/rest/api/2/status").Reply(500, "broken");
      _viewModel.Initialize(_stored);
      await _viewModel.Connecting;

      Assert.Equal("GET /rest/api/2/status: StatusCode: 500, Content: broken", _viewModel.Error?.Message);
      Assert.True(_viewModel.ShowConnectionForm);
      Assert.False(_viewModel.IsRefreshTokenRefused);
      Assert.False(_viewModel.ShowStartingTags);
      Assert.False(await _viewModel.BeforeOk());
    }

    [Fact]
    [Case("T2.2-10")]
    public async Task UsesTheStoredTokensAndLeavesThemOnOk() {
      JiraTagSourceSettings settings = _stored with { ExpiresAt = CloudStub.Start.UtcDateTime.AddMinutes(20) };
      JiraConnection connection = _cloud.Store.Add("Jira", settings);
      _viewModel.Initialize(settings);
      await _viewModel.Connecting;
      Assert.Empty(_cloud.Http.RequestsTo(HttpMethod.Post, "/oauth/token"));

      // An import refreshes the token while the window is open.
      _cloud.Clock.Advance(TimeSpan.FromMinutes(20));
      await _cloud.ClientFactory.Create(connection.Id).GetMyselfAsync(TestContext.Current.CancellationToken);
      _filter.IsAssignedToMe = false;
      await _filter.Counting;

      Assert.Equal(
          "Bearer new-access", _cloud.Http.RequestsTo(HttpMethod.Post, _countPath)[^1].Headers["Authorization"]);
      Assert.Single(_cloud.Http.RequestsTo(HttpMethod.Post, "/oauth/token"));
      Assert.False(_viewModel.IsRefreshTokenRefused);
      JiraCredentials stored = _cloud.Connections.Get(connection.Id).Settings.GetCredentials();
      Assert.Equal(("new-access", "new-refresh"), (stored.AccessToken, stored.RefreshToken));
      Assert.Equal(stored, (await ConfirmAsync()).GetCredentials());
    }

    [Fact]
    [Case("T2.2-10")]
    public async Task StoresTheTokensOfASignInOnlyOnOk() {
      JiraConnection connection = _cloud.Store.Add("Jira", _stored);
      _viewModel.Initialize(_stored);
      await _viewModel.Connecting;
      _viewModel.EditConnection();
      _viewModel.Connect();
      await _cloud.Browser.ApproveAsync();
      await _viewModel.Connecting;

      Assert.Equal(_stored.AccessToken, _cloud.Connections.Get(connection.Id).Settings.AccessToken);
      Assert.Equal("new-access", (await ConfirmAsync()).AccessToken);
    }

    [Theory]
    [Case("T2.2-4")]
    [InlineData("Unknown or invalid refresh token.")]
    [InlineData("refresh_token is invalid")]
    public async Task OffersToConnectAgainWhenTheRefreshTokenIsRefused(string description) {
      _cloud.Http.On(HttpMethod.Post, "/oauth/token")
          .Reply(403, $$"""{"error":"unauthorized_client","error_description":"{{description}}"}""")
          .Reply(200, """{"access_token":"new-access","refresh_token":"new-refresh","expires_in":3600}""");
      _viewModel.Initialize(_stored with { ExpiresAt = CloudStub.Start.UtcDateTime });
      await _viewModel.Connecting;
      Assert.True(_viewModel.IsRefreshTokenRefused);
      Assert.True(_viewModel.ShowConnectionForm);

      _viewModel.Connect();
      await _cloud.Browser.ApproveAsync();
      await _viewModel.Connecting;
      Assert.False(_viewModel.IsRefreshTokenRefused);
      Assert.Equal("new-access", (await ConfirmAsync()).AccessToken);
    }

    [Fact]
    [Case("T3.1-2")]
    public async Task ShowsTheStoredProjects() {
      _viewModel.Initialize(_stored with { ProjectModelItems = [new ProjectItem("PAY", "Payments")] });
      await _viewModel.Connecting;

      SelectionListViewModel projects = _filter.Projects;
      Assert.True(projects.IsCustom);
      Assert.Equal(["APP - App", "HID - Hidden", "PAY - Payments"], projects.VisibleItems.Select(item => item.Caption));
      Assert.Equal([false, false, true], projects.VisibleItems.Select(item => item.IsSelected));
      Assert.Equal([true, false, true], projects.VisibleItems.Select(item => item.IsEnabled));
      Assert.Equal("(1/2 selected)", projects.SelectionText);
      Assert.False(projects.AreAllSelected);
      Assert.True(_filter.Statuses.IsAll);
      Assert.Equal(["Done", "In Progress"], _filter.Statuses.VisibleItems.Select(item => item.Caption));
    }

    [Fact]
    [Case("T3.1-3")]
    public async Task CountsTheTasksOfTheCurrentChoices() {
      _viewModel.Initialize(_stored with {
        ProjectModelItems = [new ProjectItem("PAY", "Payments")],
        IssueStatusesModelItems = [new IssueStatusItem("3", "In Progress")],
      });
      await _viewModel.Connecting;
      await _filter.Counting;
      Assert.True(_filter.IsAssignedToMe);
      Assert.Equal(7, _filter.Count);

      _filter.IsAssignedToAnybody = true;
      await _filter.Counting;
      Assert.Equal(
          [
            "project in ('PAY') and status in (3) and assignee = 'account-1' ORDER BY createdDate DESC",
            "project in ('PAY') and status in (3) ORDER BY createdDate DESC",
          ],
          _countQueries);
    }

    [Fact]
    [Case("T3.1-4")]
    public async Task RefusesOkAndCountsZeroWhenNothingIsTicked() {
      _viewModel.Initialize(_stored with { ProjectModelItems = [new ProjectItem("PAY", "Payments")] });
      await _viewModel.Connecting;
      await _filter.Counting;
      int requestCount = _cloud.Http.Requests.Count;

      _filter.Projects.VisibleItems[2].IsSelected = false;
      await _filter.Counting;

      Assert.True(_filter.Projects.IsNoneSelected);
      Assert.Equal(0, _filter.Count);
      Assert.Equal(requestCount, _cloud.Http.Requests.Count);
      Assert.False(await _viewModel.BeforeOk());

      _filter.Projects.AreAllSelected = true;
      Assert.Equal("(2/2 selected)", _filter.Projects.SelectionText);
      Assert.True(await _viewModel.BeforeOk());
    }

    [Fact]
    public async Task RepeatsTheCountWhenTheChoicesChangeMeanwhile() {
      _viewModel.Initialize(_stored);
      await _viewModel.Connecting;
      await _filter.Counting;
      var hold = new StubHold();
      _cloud.Http.On(HttpMethod.Post, _countPath).ReplyHeld(hold, 200, """{"count":1}""").Reply(200, """{"count":2}""");
      int before = _countQueries.Count();

      _filter.IsAssignedToMe = false;
      await hold.Arrived;
      _filter.IsAssignedToMe = true;
      _filter.IsAssignedToMe = false;
      hold.Release();
      await _filter.Counting;

      Assert.Equal(2, _filter.Count);
      Assert.Equal(before + 2, _countQueries.Count());
    }

    [Fact]
    [Case("T3.1-5")]
    public async Task OkStoresTheChoices() {
      _viewModel.Initialize(_stored);
      await _viewModel.Connecting;
      _filter.Projects.IsCustom = true;
      _filter.Projects.VisibleItems[2].IsSelected = false;
      _filter.IsAssignedToMe = false;
      await _filter.Counting;

      JiraTagSourceSettings settings = await ConfirmAsync();
      Assert.Equal([new ProjectItem("APP", "App")], settings.ProjectModelItems);
      Assert.Empty(settings.IssueStatusesModelItems!);
      Assert.Equal(IssuesAssignedOption.All, settings.IssuesAssignedOption);
    }

    [Fact]
    [Case("T3.1-7")]
    public async Task StoresAllAsAnEmptyList() {
      _viewModel.Initialize(_stored with {
        ProjectModelItems = [new ProjectItem("PAY", "Payments")],
        IssueStatusesModelItems = [new IssueStatusItem("3", "In Progress")],
      });
      await _viewModel.Connecting;
      _filter.Projects.IsAll = true;
      _filter.Statuses.IsAll = true;
      JiraTagSourceSettings settings = await ConfirmAsync();
      Assert.Empty(settings.ProjectModelItems!);
      Assert.Empty(settings.IssueStatusesModelItems!);

      _viewModel.Initialize(settings);
      await _viewModel.Connecting;
      Assert.True(_filter.Projects.IsAll);
      Assert.True(_filter.Statuses.IsAll);
    }

    [Fact]
    [Case("T3.1-8")]
    public async Task StoresCustomAsAListEvenWithEveryItemTicked() {
      _viewModel.Initialize(_stored);
      await _viewModel.Connecting;
      _filter.Projects.IsCustom = true;
      JiraTagSourceSettings settings = await ConfirmAsync();
      Assert.Equal([new ProjectItem("APP", "App"), new ProjectItem("PAY", "Payments")], settings.ProjectModelItems);

      _viewModel.Initialize(settings);
      await _viewModel.Connecting;
      Assert.True(_filter.Projects.IsCustom);
      Assert.True(_filter.Projects.AreAllSelected);

      _cloud.Http.On(HttpMethod.Get, CloudStub.Site + "/rest/api/2/project")
          .Reply(200, """[{"key":"PAY","name":"Payments"},{"key":"APP","name":"App"},{"key":"NEW","name":"New"}]""");
      _viewModel.Initialize(settings);
      await _viewModel.Connecting;
      Assert.True(_filter.Projects.IsCustom);
      Assert.Equal([true, false, true], _filter.Projects.VisibleItems.Select(item => item.IsSelected));
    }

    [Fact]
    [Case("T3.1-9")]
    public async Task CountsAllTasksWithAQueryThatJiraAccepts() {
      _viewModel.Initialize(_stored with { IssuesAssignedOption = IssuesAssignedOption.All });
      await _viewModel.Connecting;
      await _filter.Counting;
      Assert.Equal(["project is not EMPTY ORDER BY createdDate DESC"], _countQueries);
    }

    [Theory]
    [Case("T3.1-10")]
    [InlineData(10001, true)]
    [InlineData(10000, false)]
    public async Task WarnsWhenTheChoicesMatchMoreTasksThanAnImportLoads(int count, bool isWarning) {
      _cloud.Http.On(HttpMethod.Post, _countPath).Reply(200, $$"""{"count":{{count}}}""").Reply(500, "broken");
      _viewModel.Initialize(_stored);
      await _viewModel.Connecting;
      await _filter.Counting;
      Assert.Equal(isWarning, _filter.ShowCapWarning);
      Assert.Contains("10", _filter.CapWarning);
      Assert.True(await _viewModel.BeforeOk());

      _filter.IsAssignedToMe = false;
      await _filter.Counting;
      Assert.False(_filter.ShowCapWarning);
    }

    [Fact]
    [Case("T3.1-11")]
    public async Task TicksEveryItemOnTheSwitchFromAllToCustom() {
      _viewModel.Initialize(_stored);
      await _viewModel.Connecting;
      SelectionListViewModel projects = _filter.Projects;
      projects.IsCustom = true;
      Assert.Equal([true, false, true], projects.VisibleItems.Select(item => item.IsSelected));
      Assert.Equal("(2/2 selected)", projects.SelectionText);

      projects.VisibleItems[0].IsSelected = false;
      projects.IsAll = true;
      projects.IsCustom = true;
      Assert.Equal([false, false, true], projects.VisibleItems.Select(item => item.IsSelected));
      Assert.Equal([new ProjectItem("PAY", "Payments")], (await ConfirmAsync()).ProjectModelItems);
    }

    [Fact]
    [Case("T3.1-12")]
    public async Task AcceptsOkAfterAFailedCount() {
      _cloud.Http.On(HttpMethod.Post, _countPath).Reply(500, "broken");
      _viewModel.Initialize(_stored);
      await _viewModel.Connecting;
      _filter.IsAssignedToMe = false;
      await _filter.Counting;

      Assert.True(_filter.ShowCountErrorLink);
      Assert.False(_filter.ShowCount);
      Assert.Equal(IssuesAssignedOption.All, (await ConfirmAsync()).IssuesAssignedOption);
    }

    [Fact]
    [Case("T3.1-13")]
    public async Task StartsWithAllAfterASignInToAnotherSite() {
      _viewModel.Initialize(_stored with {
        ProjectModelItems = [new ProjectItem("PAY", "Payments")],
        IssueStatusesModelItems = [new IssueStatusItem("3", "In Progress")],
        IssuesAssignedOption = IssuesAssignedOption.All,
      });
      await _viewModel.Connecting;
      Assert.True(_filter.Projects.IsCustom);
      _cloud.Http.On(HttpMethod.Get, CloudStub.Site + "/rest/api/2/myself").Reply(200, """{"accountId":"account-2"}""");

      _viewModel.EditConnection();
      _viewModel.Connect();
      await _cloud.Browser.ApproveAsync();
      await _viewModel.Connecting;
      Assert.True(_filter.Projects.IsAll);
      Assert.True(_filter.Statuses.IsAll);
      _filter.IsAssignedToMe = true;
      await _filter.Counting;
      Assert.Contains("assignee = 'account-2'", _countQueries.Last());
    }

    private static async Task WaitUntilAsync(Func<bool> condition) {
      while (!condition()) {
        await Task.Delay(5, TestContext.Current.CancellationToken);
      }
    }

    private async Task<JiraTagSourceSettings> ConfirmAsync() {
      Assert.True(await _viewModel.BeforeOk());
      await _viewModel.OnOk();
      return (JiraTagSourceSettings)_viewModel.Settings;
    }
  }
}
