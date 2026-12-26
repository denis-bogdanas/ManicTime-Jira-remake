using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.SaveWork {
  /// <summary>Tests of a push against the HTTP stub.</summary>
  public sealed class WorkPushTest : IDisposable {
    private readonly PushStub _stub = new();

    public void Dispose() => _stub.Dispose();

    [Fact]
    [Case("T5.3-4")]
    public async Task LooksUpTheKeysOnce() {
      _stub.Connect(PushStub.Settings with { IssuesAssignedOption = IssuesAssignedOption.Assigned });
      _stub.Tag("9:00", "9:30", null, "Payments", "#PAY-1 One")
          .Tag("10:00", "10:30", null, "App", "#APP-2")
          .Tag("11:00", "11:30", "again", "Payments", "#PAY-1 One");
      await _stub.PushAsync();
      RecordedRequest lookup = Assert.Single(_stub.KeyLookups);
      Assert.Equal(
          "issue in ('pay-1', 'app-2') and project in (projectsWhereUserHasPermission('Work on issues'))"
              + " and assignee = 'account-1' ORDER BY createdDate DESC",
          PushStub.GetQuery(lookup));
      Assert.Equal(1000, (int)lookup.Json["maxResults"]!);
      Assert.Equal("""["summary","project"]""", lookup.Json["fields"]!.ToJsonString());
    }

    [Fact]
    [Case("T5.3-11")]
    public async Task SendsNoKeyLookupWithoutAKey() {
      _stub.Tag("9:00", "9:30", null, "#nokey");
      PushReport report = await _stub.PushAsync();
      Assert.False(report.HasTaskEntries);
      Assert.Empty(_stub.KeyLookups);
    }

    [Fact]
    [Case("T5.3-12")]
    public async Task ReadsTheCalendarDays() {
      _stub.Tag("26:00", "26:30", null, "#PAY-1");
      Assert.False((await _stub.PushAsync()).HasTaskEntries);
      Assert.True((await _stub.PushAsync(days: 2)).HasTaskEntries);
    }

    [Fact]
    [Case("T5.3-13")]
    public async Task FollowsThePagesOfTheKeyLookup() {
      _stub.Tag("9:00", "9:30", null, "#PAY-1").Tag("10:00", "10:30", null, "#PAY-2");
      _stub.Cloud.Http.On(HttpMethod.Post, PushStub.SearchPath, PushStub.IsKeyLookup)
          .Reply(200, PushStub.CreatePage("page-2", "PAY-1"))
          .Reply(200, PushStub.CreatePage(null, "PAY-2"));
      await _stub.PushAsync();
      Assert.Equal([null, "page-2"], _stub.KeyLookups.Select(lookup => (string?)lookup.Json["nextPageToken"]));
    }

    [Fact]
    [Case("T5.3-14")]
    public async Task StopsWhenTheKeyLookupReachesTheCap() {
      _stub.Tag("9:00", "9:30", null, "#PAY-1");
      _stub.Cloud.Http.On(HttpMethod.Post, PushStub.SearchPath, PushStub.IsKeyLookup)
          .Reply(200, PushStub.CreatePage("next", "PAY-1"));
      var error = await Assert.ThrowsAsync<SearchCapException>(() => _stub.PushAsync());
      Assert.Contains("more than 10,000 tasks", error.Message);
      Assert.Equal(100, _stub.KeyLookups.Count);
    }
  }
}
