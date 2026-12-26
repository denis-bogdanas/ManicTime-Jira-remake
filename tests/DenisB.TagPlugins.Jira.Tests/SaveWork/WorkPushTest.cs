using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Microsoft.Extensions.Logging;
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
              + " ORDER BY createdDate DESC",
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

    [Fact]
    [Case("T5.5-1")]
    [Case("T5.5-2")]
    public async Task CreatesAWorklogOnce() {
      _stub.Tag("9:00", "10:00", "n1", "#PAY-1");
      PushRow row = Assert.Single((await _stub.PushAsync()).Rows);
      Assert.Equal(new PushRow(PushStub.Day, "PAY-1", TimeSpan.FromHours(1), "n1", PushAction.Add), row);
      RecordedRequest request = _stub.Cloud.Http.Requests[^1];
      Assert.Equal(
          """{"timeSpentSeconds":3600.0,"started":"2026-01-08T09:00:00.000+0000","comment":"n1"}""", request.Body);

      row = Assert.Single((await _stub.PushAsync()).Rows);
      Assert.Equal(PushAction.Skip, row.Action);
      Assert.Equal(SkipReason.AlreadySaved, row.SkipReason);
      Assert.Equal(["POST PAY-1"], _stub.Writes);
    }

    [Theory]
    [Case("T5.5-3")]
    [Case("T5.5-7")]
    [Case("T5.5-8")]
    [Case("T5.5-9")]
    [InlineData("#PAY-1", "9:00", "10:30", "Fix")]
    [InlineData("#PAY-1", "9:15", "10:15", "Fix")]
    [InlineData("#PAY-1", "9:00", "10:00", "fix")]
    [InlineData("#PAY-1", "9:00", "10:00", null)]
    [InlineData("#PAY-2", "9:00", "10:00", "Fix")]
    public async Task ReplacesTheWorklogOfAChangedEntry(string tag, string start, string end, string? note) {
      _stub.Worklog("PAY-1", "9:00", 60, "Fix").Tag(start, end, note, tag);
      await _stub.PushAsync();
      Assert.Equal(["DELETE PAY-1/100", "POST " + tag[1..]], _stub.Writes);
      Assert.Single(_stub.Worklogs);
      Assert.DoesNotContain(_stub.Cloud.Http.Requests, request => request.Path.EndsWith("mypermissions"));

      await _stub.PushAsync();
      Assert.Equal(2, _stub.Writes.Count);
    }

    [Fact]
    [Case("T5.5-4")]
    [Case("T5.5-10")]
    public async Task DeletesTheWorklogsWithoutAnEntry() {
      _stub.Worklog("PAY-1", "12:00", 15, "manual entry").Worklog("APP-3", "9:00", 30)
        .Tag("9:00", "9:30", null, "#PAY-1");
      await _stub.PushAsync();
      Assert.Equal(["PAY-1 09:00 30"], _stub.Worklogs);
      Assert.Equal(["DELETE PAY-1/100", "DELETE APP-3/101", "POST PAY-1"], _stub.Writes);
      Assert.Equal(
          "worklogAuthor = currentUser() AND worklogDate >= \"2026-01-08\" AND worklogDate <= \"2026-01-08\"",
          PushStub.GetQuery(_stub.Cloud.Http.Requests.First(
              request => request.Path == PushStub.SearchPath && PushStub.IsWorklogSearch(request))));
    }

    [Theory]
    [Case("T5.5-6")]
    [Case("T5.5-28")]
    [Case("T8-2")]
    [InlineData(true, "POST /rest/api/2/issue/PAY-1/worklog: StatusCode: 500, Content: broken")]
    [InlineData(false, "POST /rest/api/2/issue/PAY-1/worklog: Jira gave no answer.")]
    public async Task GoesOnAfterAFailedCreate(bool hasAnswer, string message) {
      _stub.Tag("9:00", "9:30", null, "#PAY-1").Tag("10:00", "10:30", null, "#APP-1");
      StubRoute route = _stub.Cloud.Http.On(HttpMethod.Post, PushStub.GetWorklogPath("PAY-1"));
      _ = hasAnswer ? route.Reply(500, "broken") : route.CloseConnection();
      PushReport report = await _stub.PushAsync();
      Assert.StartsWith(message, report.Rows[0].Error!.Message);
      string line = Assert.Single(_stub.Cloud.Log.GetLines(LogLevel.Error));
      Assert.StartsWith("Add of the worklog of PAY-1 on 2026-01-08 failed.", line);
      Assert.Contains(message, line);
      Assert.Null(report.Rows[1].Error);
      Assert.Equal(["APP-1 10:00 30"], _stub.Worklogs);
    }

    [Fact]
    [Case("T5.5-11")]
    public async Task DeletesTheWorklogsOfARangeWithoutJiraTags() {
      _stub.Worklog("PAY-1", "9:00", 60);
      PushReport report = await _stub.PushAsync();
      Assert.False(report.HasTaskEntries);
      Assert.Empty(_stub.Worklogs);
      Assert.Empty(_stub.KeyLookups);
    }

    [Fact]
    [Case("T5.5-12")]
    public async Task FollowsAMergeAndASplit() {
      _stub.Tag("9:00", "9:30", "n", "#PAY-1").Tag("9:40", "10:00", "n", "#PAY-1");
      await _stub.PushAsync();
      _stub.Timeline.Clear();
      _stub.Tag("9:00", "10:00", "n", "#PAY-1");
      await _stub.PushAsync();
      Assert.Equal(["PAY-1 09:00 60 n"], _stub.Worklogs);
      _stub.Timeline.Clear();
      _stub.Tag("9:00", "9:20", "n", "#PAY-1").Tag("9:40", "10:00", "n", "#PAY-1");
      await _stub.PushAsync();
      Assert.Equal(["PAY-1 09:00 20 n", "PAY-1 09:40 20 n"], _stub.Worklogs);
    }

    [Fact]
    [Case("T5.5-13")]
    public async Task KeepsOneOfTwoEqualWorklogs() {
      _stub.Worklog("PAY-1", "9:00", 30).Worklog("PAY-1", "9:00", 30).Tag("9:00", "9:30", null, "#PAY-1");
      Assert.Equal(
          [PushAction.Delete, PushAction.Skip], (await _stub.PushAsync()).Rows.Select(row => row.Action));
      Assert.Equal(["DELETE PAY-1/101"], _stub.Writes);
    }

    [Fact]
    [Case("T5.5-14")]
    [Case("T5.5-15")]
    [Case("T5.5-17")]
    public async Task TouchesOnlyTheWorklogsOfTheUserInTheRange() {
      _stub.Worklog("APP-3", "-1:59", 1).Worklog("APP-3", "0:00", 1).Worklog("APP-3", "23:59", 1);
      _stub.Worklog("APP-3", "24:00", 1).Worklog("APP-3", "9:00", 1, "theirs", user: "account-2");
      await _stub.PushAsync();
      Assert.Equal(["DELETE APP-3/101", "DELETE APP-3/102"], _stub.Writes);
    }

    [Theory]
    [Case("T5.5-16")]
    [InlineData("one\r\ntwo")]
    [InlineData(" spaces ")]
    [InlineData("Zażółć gęślą 日本")]
    public async Task ComparesTheNoteAsItIs(string note) {
      _stub.Tag("9:00", "9:30", note, "#PAY-1");
      await _stub.PushAsync();
      Assert.Equal(PushAction.Skip, Assert.Single((await _stub.PushAsync()).Rows).Action);
      Assert.Single(_stub.Writes);
    }

    [Theory]
    [Case("T5.5-31")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task TakesABlankNoteForNone(string? note) {
      _stub.Tag("9:00", "9:30", note, "#PAY-1");
      await _stub.PushAsync();
      Assert.DoesNotContain("comment", _stub.Cloud.Http.Requests[^1].Body);
      Assert.Equal(PushAction.Skip, Assert.Single((await _stub.PushAsync()).Rows).Action);
    }

    [Fact]
    [Case("T5.5-20")]
    public async Task CreatesOnTheNextPushWhatFailedBefore() {
      _stub.Worklog("PAY-1", "9:00", 60).Tag("9:00", "10:30", null, "#PAY-1");
      StubRoute fault = _stub.Cloud.Http.On(HttpMethod.Post, PushStub.GetWorklogPath("PAY-1")).Reply(500, "broken");
      PushReport report = await _stub.PushAsync();
      Assert.Equal([PushAction.Delete, PushAction.Add], report.Rows.Select(row => row.Action));
      Assert.Null(report.Rows[0].Error);
      Assert.NotNull(report.Rows[1].Error);
      Assert.Empty(_stub.Worklogs);
      _stub.Cloud.Http.Remove(fault);
      Assert.Null(Assert.Single((await _stub.PushAsync()).Rows).Error);
      Assert.Equal(["PAY-1 09:00 90"], _stub.Worklogs);
    }

    [Theory]
    [Case("T5.5-25")]
    [Case("T5.5-26")]
    [Case("T5.5-34")]
    [InlineData("GET", "/rest/api/2/myself")]
    [InlineData("POST", "/rest/api/3/search/jql")]
    [InlineData("GET", "/rest/api/2/issue/APP-1/worklog")]
    public async Task WritesNothingWhenAReadFails(string method, string path) {
      _stub.Worklog("PAY-1", "9:00", 60).Tag("9:00", "10:30", null, "#PAY-1").Tag("11:00", "11:30", null, "#APP-1");
      _stub.Cloud.Http.On(new HttpMethod(method), CloudStub.Site + path).Reply(500, "broken");
      var error = await Assert.ThrowsAsync<JiraApiException>(() => _stub.PushAsync());
      Assert.StartsWith($"{method} {path}: StatusCode: 500", error.Message);
      Assert.Empty(_stub.Writes);
    }

    [Fact]
    [Case("T5.5-25")]
    public async Task FinishesAllReadsBeforeTheFirstWrite() {
      _stub.Worklog("PAY-1", "9:00", 60).Tag("9:00", "10:30", null, "#PAY-1").Tag("11:00", "11:30", null, "#APP-1");
      await _stub.PushAsync();
      Assert.Equal(
          [
            "GET /rest/api/2/myself",
            "POST /rest/api/3/search/jql",
            "POST /rest/api/3/search/jql",
            "GET /rest/api/2/issue/PAY-1/worklog",
            "GET /rest/api/2/issue/APP-1/worklog",
            "DELETE /rest/api/2/issue/PAY-1/worklog/100",
            "POST /rest/api/2/issue/PAY-1/worklog",
            "POST /rest/api/2/issue/APP-1/worklog",
          ],
          _stub.Cloud.Http.Requests.Select(request => request.ToString().Replace(CloudStub.Site, "")));
    }

    [Fact]
    [Case("T5.5-27")]
    public async Task TakesAnIssueThatIsNotFoundAsOneWithoutWorklogs() {
      _stub.Tag("9:00", "9:30", null, "#PAY-1");
      _stub.Cloud.Http.On(HttpMethod.Get, PushStub.GetWorklogPath("PAY-1")).Reply(404, "gone");
      Assert.Null(Assert.Single((await _stub.PushAsync()).Rows).Error);
      Assert.Equal(["PAY-1 09:00 30"], _stub.Worklogs);
    }

    [Fact]
    [Case("T5.5-29")]
    public async Task FollowsThePagesOfTheWorklogSearch() {
      _stub.Worklog("APP-3", "9:00", 30).Tag("9:00", "9:30", null, "#PAY-1");
      _stub.Cloud.Http.On(HttpMethod.Post, PushStub.SearchPath, PushStub.IsWorklogSearch)
          .Reply(200, PushStub.CreatePage("page-2", "PAY-1"))
          .Reply(200, PushStub.CreatePage(null, "APP-3"));
      await _stub.PushAsync();
      Assert.Equal(["DELETE APP-3/100", "POST PAY-1"], _stub.Writes);
    }

    [Fact]
    [Case("T5.5-35")]
    public async Task StopsWhenTheWorklogSearchReachesTheCap() {
      _stub.Tag("9:00", "9:30", null, "#PAY-1");
      _stub.Cloud.Http.On(HttpMethod.Post, PushStub.SearchPath, PushStub.IsWorklogSearch)
          .Reply(200, PushStub.CreatePage("next"));
      await Assert.ThrowsAsync<SearchCapException>(() => _stub.PushAsync());
      Assert.Equal(101, _stub.Cloud.Http.RequestsTo(HttpMethod.Post, PushStub.SearchPath).Count);
      Assert.Empty(_stub.Writes);
    }

    [Fact]
    [Case("T5.5-30")]
    public async Task CutsTheStartToWholeSeconds() {
      _stub.Tag("9:00:17.4", "9:30:17.4", null, "#PAY-1");
      await _stub.PushAsync();
      Assert.Equal("2026-01-08T09:00:17.000+0000", (string?)_stub.Cloud.Http.Requests[^1].Json["started"]);
      Assert.Equal(PushAction.Skip, Assert.Single((await _stub.PushAsync()).Rows).Action);
    }

    [Fact]
    [Case("T5.5-33")]
    public async Task CreatesDayByDay() {
      _stub.Tag("9:00", "9:30", null, "App", "#APP-1").Tag("33:00", "33:30", null, "Payments", "#PAY-1");
      PushReport report = await _stub.PushAsync(days: 2);
      Assert.Equal(["POST APP-1", "POST PAY-1"], _stub.Writes);
      Assert.Equal(["APP-1", "PAY-1"], report.Rows.Select(row => row.TaskKey));
    }

    [Fact]
    [Case("T5.5-18")]
    public async Task ReconcilesAllProjectsAtOnce() {
      _stub.Tag("9:00", "9:30", null, "#ELSE-1").Tag("10:00", "10:30", null, "#APP-1")
        .Tag("11:00", "11:30", null, "#PAY-1");
      await _stub.PushAsync();
      Assert.Equal(["POST PAY-1", "POST APP-1", "POST ELSE-1"], _stub.Writes);

      PushReport second = await _stub.PushAsync();
      Assert.Equal(3, _stub.Writes.Count);
      Assert.All(second.Rows, row => Assert.Equal(SkipReason.AlreadySaved, row.SkipReason));
      Assert.Equal(3, second.Rows.Count);
    }

    [Theory]
    [Case("T5.5-21")]
    [InlineData("2026-01-08", "America/New_York", "2026-01-08T09:00:00.000-0500")]
    [InlineData("2026-07-08", "America/New_York", "2026-07-08T09:00:00.000-0400")]
    [InlineData("2026-07-08", "Europe/Bucharest", "2026-07-08T09:00:00.000+0300")]
    public void StartsAtTheSameWallClockTime(string day, string timeZone, string started) {
      var item = new WorkItem(DateTime.Parse(day).AddHours(9), TimeSpan.FromHours(1), ["PAY-1"], null, []);
      WorklogDraft worklog = WorklogDraft.Create(item, TimeZoneInfo.FindSystemTimeZoneById(timeZone));
      Assert.Equal(started, JiraTimeConverter.Format(worklog.Started));
    }

    [Fact]
    [Case("T5.5-4")]
    [Case("T5.5-5")]
    public async Task ReportsTheDeletedWorklogsFirst() {
      _stub.Worklog("PAY-1", "33:00", 90, "Fix").Tag("9:00", "9:30", null, "#PAY-2");
      PushReport report = await _stub.PushAsync(days: 2);
      var row = new PushRow(PushStub.Day.AddDays(1), "PAY-1", TimeSpan.FromMinutes(90), "Fix", PushAction.Delete);
      Assert.Equal(row, report.Rows[0]);
      Assert.Equal((PushAction.Add, "PAY-2"), (report.Rows[1].Action, report.Rows[1].TaskKey));
    }

    [Fact]
    [Case("T5.5-22")]
    [Case("T5.5-32")]
    public async Task GoesOnAfterAFailedDeletion() {
      _stub.Worklog("PAY-1", "9:00", 30).Worklog("APP-1", "10:00", 30);
      StubRoute fault = _stub.Cloud.Http.On(HttpMethod.Delete, PushStub.GetWorklogPath("PAY-1") + "/100");
      fault.Reply(500, "broken");
      PushReport report = await _stub.PushAsync();
      Assert.False(report.HasTaskEntries);
      Assert.Equal([("PAY-1", true), ("APP-1", false)], report.Rows.Select(row => (row.TaskKey, row.Error != null)));
      Assert.Equal(["PAY-1 09:00 30"], _stub.Worklogs);
      Assert.StartsWith(
          "Delete of the worklog of PAY-1 on 2026-01-08 failed.",
          Assert.Single(_stub.Cloud.Log.GetLines(LogLevel.Error)));
      _stub.Cloud.Http.Remove(fault);
      Assert.Null(Assert.Single((await _stub.PushAsync()).Rows).Error);
      Assert.Empty(_stub.Worklogs);
    }

    [Fact]
    [Case("T5.3-7")]
    public async Task SkipsAnEntryWhoseTaskJiraDoesNotReturn() {
      _stub.UnknownKeys.Add("PAY-9");
      _stub.Tag("9:00", "9:30", null, "#PAY-1").Tag("10:00", "10:30", "n", "#PAY-9");
      PushReport report = await _stub.PushAsync();
      Assert.Equal([PushAction.Add, PushAction.Skip], report.Rows.Select(row => row.Action));
      Assert.Equal(("PAY-9", SkipReason.TaskNotReturned), (report.Rows[1].TaskKey, report.Rows[1].SkipReason));
      Assert.Null(report.Rows[1].Error);
      Assert.DoesNotContain(_stub.Cloud.Http.Requests, request => request.Path.Contains("PAY-9"));
      Assert.True(report.HasTaskEntries);
    }

    [Fact]
    [Case("T5.5-24")]
    public async Task KeepsTheWorklogsOfATaskThatJiraDoesNotReturn() {
      _stub.UnknownKeys.Add("PAY-1");
      _stub.Worklog("PAY-1", "9:00", 30).Worklog("PAY-1", "12:00", 30).Worklog("PAY-2", "9:00", 30);
      _stub.Tag("9:00", "9:30", null, "#pay-1");
      await _stub.PushAsync();
      Assert.Equal(["DELETE PAY-2/102"], _stub.Writes);
    }

    [Fact]
    [Case("T5.3-17")]
    public async Task KeepsTheWorklogsOfAnEntryWithTwoJiraTags() {
      _stub.Worklog("PAY-1", "23:30", 30).Worklog("PAY-1", "24:00", 30).Worklog("APP-1", "9:00", 30);
      _stub.Tag("23:30", "24:30", null, "#pay-1 One", "#APP-1 Two").Tag("8:00", "8:30", null, "#APP-1");
      PushReport report = await _stub.PushAsync(days: 2);
      Assert.Equal(
          [("APP-1", null), ("pay-1, APP-1", SkipReason.SeveralTasks), ("pay-1, APP-1", SkipReason.SeveralTasks)],
          report.Rows.Select(row => (row.TaskKey, row.SkipReason)).OrderBy(row => row.SkipReason != null));
      Assert.Equal(["POST APP-1"], _stub.Writes);
      Assert.Contains("('app-1')", PushStub.GetQuery(Assert.Single(_stub.KeyLookups)));
    }

    [Fact]
    [Case("T5.3-15")]
    public async Task UsesTheKeyAsJiraReturnsIt() {
      _stub.Worklog("PAY-2", "9:00", 30).Tag("9:00", "9:30", null, "#pay-1").Tag("9:00", "9:30", null, "#Pay-2");
      PushReport report = await _stub.PushAsync();
      Assert.Equal(["PAY-1", "PAY-2"], report.Rows.Select(row => row.TaskKey));
      Assert.Equal(["POST PAY-1"], _stub.Writes);
    }

    [Fact]
    [Case("T5.5-23")]
    public async Task FollowsThePagesOfAWorklogRead() {
      _stub.Tag("9:00", "9:30", null, "#PAY-1");
      const string page = """
          {"total":2,"worklogs":[{"id":"ID","author":{"accountId":"USER"},
          "started":"2026-01-08T12:00:00.000+0000","timeSpentSeconds":600}]}
          """;
      _stub.Cloud.Http.On(HttpMethod.Get, PushStub.GetWorklogPath("PAY-1"))
          .Reply(200, page.Replace("ID", "7").Replace("USER", "account-2"))
          .Reply(200, page.Replace("ID", "8").Replace("USER", "account-1"));
      await _stub.PushAsync();
      Assert.Equal(["DELETE PAY-1/8", "POST PAY-1"], _stub.Writes);
      IReadOnlyList<RecordedRequest> reads =
          _stub.Cloud.Http.RequestsTo(HttpMethod.Get, PushStub.GetWorklogPath("PAY-1"));
      Assert.Equal([null, "1"], reads.Select(read => read.Query.GetValueOrDefault("startAt")));
      long start = new DateTimeOffset(PushStub.ToTime("0:00"), TimeSpan.Zero).ToUnixTimeMilliseconds();
      Assert.All(reads, read => {
        Assert.Equal($"{start - 1}", read.Query["startedAfter"]);
        Assert.Equal($"{start + 86400000}", read.Query["startedBefore"]);
      });
    }

    [Fact]
    [Case("T5.3-6")]
    public async Task SplitsAtMidnight() {
      _stub.Tag("23:29:30", "24:30", null, "#PAY-1");
      await _stub.PushAsync(days: 2);
      Assert.Equal(["PAY-1 23:29 31", "PAY-1 24:00 30"], _stub.Worklogs);
    }

    [Theory]
    [Case("T5.4-8")]
    [InlineData(20, 1)]
    [InlineData(60, 1)]
    [InlineData(89.9, 1)]
    [InlineData(90, 2)]
    [InlineData(629, 10)]
    [InlineData(640, 11)]
    public void SendsWholeMinutes(double seconds, int minutes) {
      var item = new WorkItem(PushStub.ToTime("9:00"), TimeSpan.FromSeconds(seconds), ["PAY-1"], null, []);
      Assert.Equal(minutes * 60, WorklogDraft.Create(item, TimeZoneInfo.Utc).Seconds);
    }
  }
}
