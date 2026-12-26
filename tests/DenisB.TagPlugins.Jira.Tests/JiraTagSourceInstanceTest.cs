using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests {
  /// <summary>Tests of the import of the tasks as tags.</summary>
  public sealed class JiraTagSourceInstanceTest : IDisposable {
    private const string _searchPath = CloudStub.Site + "/rest/api/3/search/jql";

    private static readonly JiraTagSourceSettings _settings =
        new JiraTagSourceSettings().WithCredentials(CloudStub.Credentials) with {
          ProjectModelItems = [new ProjectItem("PAY", "Payments"), new ProjectItem("APP", "App")],
          IssueStatusesModelItems = [new IssueStatusItem("3", "In Progress"), new IssueStatusItem("10001", "Done")],
        };

    private readonly CloudStub _cloud = new();
    private readonly TestTagSourceCache _cache = new();

    private JiraTagSourceInstance? _instance;

    private IReadOnlyList<RecordedRequest> _searches => _cloud.Http.RequestsTo(HttpMethod.Post, _searchPath);

    public void Dispose() {
      _instance?.Dispose();
      _cloud.Dispose();
    }

    [Fact]
    [Case("T4-2")]
    public void MakesTwoTagsOfEachTask() {
      _cloud.Http.On(HttpMethod.Post, _searchPath)
          .Reply(200, CreatePage(null, ("PAY-1", "Comma, test \\\"q\\\" end", "Pay, ments")));
      Import(_settings);
      Assert.Equal(["Pay ments", "#PAY-1 \"Comma test \\\"q\\\" end\""], _cache.Updates[0][0].Tags);
      Assert.False(_cache.Updates[0][0].IsApproved);
    }

    [Fact]
    [Case("T4-13")]
    public void WritesTheSummaryAsJsonText() {
      _cloud.Http.On(HttpMethod.Post, _searchPath).Reply(200, CreatePage(
          null,
          ("PAY-1", "a \\\"b\\\" c", "Test, one"),
          ("PAY-2", "C:\\\\temp", "Test, one"),
          ("PAY-3", "x, y", "Test, one"),
          ("PAY-4", "\u00dcn\u00efcode \u2713 it's a/b", "Test, one"),
          ("PAY-5", "a\\tb", "Test, one")));
      Import(_settings);
      string[] expected = [
        "Test one, #PAY-1 \"a \\\"b\\\" c\"",
        "Test one, #PAY-2 \"C:\\\\temp\"",
        "Test one, #PAY-3 \"x y\"",
        "Test one, #PAY-4 \"\u00dcn\u00efcode \u2713 it's a/b\"",
        "Test one, #PAY-5 \"a\\tb\"",
      ];
      Assert.Equal(expected, _cache.Tags);
    }

    [Fact]
    [Case("T4-3")]
    public void SearchesWithTheStoredChoices() {
      _cloud.Http.On(HttpMethod.Post, _searchPath).Reply(200, CreatePage(null));
      Import(_settings);
      _instance!.UpdateSettings(_settings with { IssuesAssignedOption = IssuesAssignedOption.All });
      _instance.RefreshAndStartTimer();

      Assert.Equal(
          "project in ('PAY', 'APP') and status in (3, 10001) and assignee = 'account-1' ORDER BY createdDate DESC",
          (string?)_searches[0].Json["jql"]);
      Assert.Equal(
          "project in ('PAY', 'APP') and status in (3, 10001) ORDER BY createdDate DESC",
          (string?)_searches[1].Json["jql"]);
      Assert.Equal(1000, (int)_searches[0].Json["maxResults"]!);
      Assert.Equal("""["summary","project"]""", _searches[0].Json["fields"]!.ToJsonString());
      Assert.Null(_searches[0].Json["nextPageToken"]);
    }

    [Fact]
    [Case("T4-4")]
    public void ReplacesTheList() {
      _cloud.Http.On(HttpMethod.Post, _searchPath)
          .Reply(200, CreatePage(null, ("PAY-1", "One", "Payments"), ("PAY-2", "Two", "Payments")))
          .Reply(200, CreatePage(null, ("PAY-2", "Two", "Payments")));
      Import(_settings);
      _instance!.RefreshAndStartTimer();
      Assert.Equal(["Payments, #PAY-2 \"Two\""], _cache.Tags);
    }

    [Fact]
    [Case("T4-5")]
    public void LoadsAllPages() {
      _cloud.Http.On(HttpMethod.Post, _searchPath)
          .Reply(200, CreatePage("page-2", ("PAY-1", "One", "Payments")))
          .Reply(200, CreatePage(null, ("PAY-2", "Two", "Payments")));
      Import(_settings);
      Assert.Equal(["Payments, #PAY-1 \"One\"", "Payments, #PAY-2 \"Two\""], _cache.Tags);
      Assert.Equal("page-2", (string?)_searches[1].Json["nextPageToken"]);
    }

    [Fact]
    [Case("T4-9")]
    public void WarnsWhenItStopsAtTheCap() {
      _cloud.Http.On(HttpMethod.Post, _searchPath)
          .Reply(200, CreatePage("next", [.. Enumerable.Repeat(("PAY-1", "One", "Payments"), 100)]));
      Import(_settings);
      Assert.Equal(100, _searches.Count);
      Assert.Equal(10000, _cache.Updates[0].Count);
      Assert.Contains("10000", Assert.Single(_cloud.Log.GetLines(LogLevel.Warning)));

      string lastPage = CreatePage(null, ("PAY-2", "Two", "Payments"));
      _cloud.Http.On(HttpMethod.Post, _searchPath)
          .Reply(_ => new StubAnswer(200, _searches.Count % 100 == 0 ? lastPage : CreatePage("next")));
      _instance!.RefreshAndStartTimer();
      Assert.Equal(200, _searches.Count);
      Assert.Single(_cache.Updates[1]);
      Assert.Single(_cloud.Log.GetLines(LogLevel.Warning));
    }

    [Theory]
    [Case("T4-6")]
    [InlineData(null, "cloud-1")]
    [InlineData("account-1", "")]
    [InlineData("account-1", null)]
    public void LoadsNothingForAnIncompleteConnection(string? userName, string? cloudId) {
      Import(_settings with { Username = userName, CloudId = cloudId, Url = "https://jira.example.com" });
      Assert.Empty(_cloud.Http.Requests);
      Assert.Empty(_cache.Updates);
    }

    [Theory]
    [Case("T4-10")]
    [InlineData(true)]
    [InlineData(false)]
    public void KeepsTheListAndLogsTheErrorWhenAPageFails(bool isFirstPage) {
      _cloud.Http.On(HttpMethod.Post, _searchPath)
          .Reply(200, CreatePage("page-2", ("PAY-1", "One", "Payments")))
          .Reply(500, "broken");
      if (isFirstPage) {
        _cloud.Http.On(HttpMethod.Post, _searchPath).Reply(500, "broken");
      }
      Assert.Throws<JiraApiException>(() => Import(_settings));
      Assert.Empty(_cache.Updates);
      Assert.Contains("StatusCode: 500, Content: broken", Assert.Single(_cloud.Log.GetLines(LogLevel.Error)));
    }

    [Fact]
    [Case("T4-11")]
    public async Task ImportsOnceMoreWhenTheSettingsChangeMeanwhile() {
      var hold = new StubHold();
      _cloud.Http.On(HttpMethod.Post, _searchPath)
          .ReplyHeld(hold, 200, CreatePage(null, ("PAY-1", "One", "Payments")))
          .Reply(200, CreatePage(null, ("APP-1", "Two", "App")));
      var import = Task.Run(() => Import(_settings), TestContext.Current.CancellationToken);
      await hold.Arrived;
      _instance!.UpdateSettings(_settings with { ProjectModelItems = [new ProjectItem("APP", "App")] });
      _instance.RefreshAndStartTimer();
      Assert.Single(_searches);
      hold.Release();
      await import;

      Assert.Equal(2, _searches.Count);
      Assert.StartsWith("project in ('APP')", (string?)_searches[1].Json["jql"]);
      Assert.Equal(["#PAY-1 \"One\"", "#APP-1 \"Two\""], _cache.Updates.Select(update => update[0].Tags[1]));
    }

    [Theory]
    [Case("T4-12")]
    [InlineData(200)]
    [InlineData(500)]
    public async Task EndsASecondImportAtOnce(int status) {
      var hold = new StubHold();
      _cloud.Http.On(HttpMethod.Post, _searchPath)
          .ReplyHeld(hold, status, CreatePage(null, ("PAY-1", "One", "Payments")))
          .Reply(200, CreatePage(null));
      var import = Task.Run(() => Import(_settings), TestContext.Current.CancellationToken);
      await hold.Arrived;
      // A refresh of the token saves the settings, but the tasks to import are the same.
      _instance!.UpdateSettings(_settings with { AccessToken = "new-access" });
      _instance.RefreshAndStartTimer();
      hold.Release();
      await (status == 200 ? import : Assert.ThrowsAsync<JiraApiException>(() => import));

      Assert.Single(_searches);
      Assert.Equal(status == 200 ? 1 : 0, _cache.Updates.Count);
      _instance.RefreshAndStartTimer();
      Assert.Equal(2, _searches.Count);
    }

    private static string CreatePage(
      string? nextPageToken,
      params (string Key, string Summary, string Project)[] tasks) {
      IEnumerable<string> issues = tasks.Select(task => $$"""
          { "key": "{{task.Key}}", "fields": {
            "project": { "key": "PAY", "name": "{{task.Project}}" }, "summary": "{{task.Summary}}" } }
          """);
      string token = nextPageToken == null ? "" : $"\"nextPageToken\":\"{nextPageToken}\",";
      return $"{{{token}\"issues\":[{string.Join(",", issues)}]}}";
    }

    private void Import(JiraTagSourceSettings settings) {
      JiraConnection connection = _cloud.Store.Add("Jira", settings);
      _instance = new JiraTagSourceInstance(
          new TaskImport(_cloud.ClientFactory, _cloud.Log.CreateLogger<TaskImport>()),
          _cloud.Log.CreateLogger<JiraTagSourceInstance>(),
          settings);
      _instance.Initialize(connection.Id, _cache);
      _instance.RefreshAndStartTimer();
    }
  }
}
