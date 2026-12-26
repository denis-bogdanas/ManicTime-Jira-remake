using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.LiveTests.Support;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.LiveTests {
  /// <summary>Live tests of a push. Each looks at what Jira holds after it.</summary>
  public class PushTest(LiveSite site) {
    [Fact]
    [Case("T5.3-7")]
    public async Task SkipsADeletedTask() {
      DateOnly day = site.StartOnNewDay();
      await using LiveTask task = await site.CreateTaskAsync();
      await using LiveTask deleted = await site.CreateTaskAsync();
      await site.DeleteTaskAsync(deleted.Key);
      site.Tag(day, "9:00", "9:30", null, deleted);
      site.Tag(day, "10:00", "10:30", null, task);
      site.Http.Clear();

      PushReport report = await site.PushAsync(day);

      Assert.Equal([SkipReason.TaskNotReturned, null], report.Rows.Select(row => row.SkipReason));
      Assert.All(report.Rows, row => Assert.Null(row.Error));
      Assert.Contains("POST /rest/api/3/search/jql 200", site.Http.Calls);
      Assert.Single(await site.GetWorklogsAsync(task, day));
    }

    [Fact]
    [Case("T5.4-8")]
    public async Task SavesWholeMinutes() {
      DateOnly day = site.StartOnNewDay();
      await using LiveTask task = await site.CreateTaskAsync();
      site.Tag(day, "9:00:00", "9:10:40", null, task);
      site.Tag(day, "10:00:00", "10:00:20", null, task);
      await PushWithoutErrorAsync(day);
      Assert.Equal([660, 60], (await site.GetWorklogsAsync(task, day)).Select(worklog => worklog.TimeSpentSeconds));
    }

    [Fact]
    [Case("T5.5-1")]
    [Case("T5.5-2")]
    [Case("T5.5-3")]
    public async Task KeepsAWorklogUntilItsTagEntryChanges() {
      DateOnly day = site.StartOnNewDay();
      await using LiveTask task = await site.CreateTaskAsync();
      site.Tag(day, "9:00", "10:00", "n1", task);
      await PushWithoutErrorAsync(day);
      JiraWorklog first = Assert.Single(await site.GetWorklogsAsync(task, day));
      Assert.Equal(
          (site.ToTime(day, "9:00"), 3600, "n1"), (first.Started, first.TimeSpentSeconds, first.Comment));

      await PushWithoutErrorAsync(day);
      Assert.Equal(first, Assert.Single(await site.GetWorklogsAsync(task, day)));

      site.Timeline.Clear();
      site.Tag(day, "9:15", "9:45", "n1", task);
      await PushWithoutErrorAsync(day);
      JiraWorklog changed = Assert.Single(await site.GetWorklogsAsync(task, day));
      Assert.NotEqual(first.Id, changed.Id);
      Assert.Equal((site.ToTime(day, "9:15"), 1800), (changed.Started, changed.TimeSpentSeconds));
    }

    [Fact]
    [Case("T5.5-10")]
    public async Task DeletesTheWorklogOfARemovedTagEntry() {
      DateOnly day = site.StartOnNewDay();
      await using LiveTask task = await site.CreateTaskAsync();
      site.Tag(day, "9:00", "10:00", null, task);
      await PushWithoutErrorAsync(day);
      Assert.Single(await site.GetWorklogsAsync(task, day));

      site.Timeline.Clear();
      await site.WaitUntilFoundAsync(PushQuery.FindWorklogs(day, day), task.Key);
      await PushWithoutErrorAsync(day);
      Assert.Empty(await site.GetWorklogsAsync(task, day));
    }

    [Fact]
    [Case("T5.5-14")]
    public async Task LeavesTheWorklogsOfTheDaysAround() {
      DateOnly day = site.StartOnNewDay();
      await using LiveTask task = await site.CreateTaskAsync();
      DateTimeOffset before = site.ToTime(day.AddDays(-1), "23:59");
      DateTimeOffset after = site.ToTime(day.AddDays(1), "0:00");
      foreach (DateTimeOffset start in new[] { before, site.ToTime(day, "0:00"), site.ToTime(day, "23:59"), after }) {
        await site.AddWorklogAsync(task, start, 30);
      }
      await site.WaitUntilFoundAsync(PushQuery.FindWorklogs(day, day), task.Key);

      PushReport report = await PushWithoutErrorAsync(day);

      Assert.Equal([PushAction.Delete, PushAction.Delete], report.Rows.Select(row => row.Action));
      Assert.Equal([before, after], (await site.GetWorklogsAsync(task, day)).Select(worklog => worklog.Started));
    }

    [Fact]
    [Case("T5.5-16")]
    public async Task RecognisesEveryNote() {
      DateOnly day = site.StartOnNewDay();
      await using LiveTask task = await site.CreateTaskAsync();
      site.Tag(day, "9:00", "9:30", "one\ntwo", task);
      site.Tag(day, "10:00", "10:30", "one\r\ntwo", task);
      site.Tag(day, "11:00", "11:30", " space at each end ", task);
      site.Tag(day, "12:00", "12:30", "Zażółć gęślą jaźń, 日本語 😀", task);
      site.Tag(day, "13:00", "13:30", string.Concat(Enumerable.Repeat("0123456789", 30)), task);
      await PushWithoutErrorAsync(day);
      IReadOnlyList<JiraWorklog> worklogs = await site.GetWorklogsAsync(task, day);
      Assert.Equal(5, worklogs.Count);
      Assert.Contains("日本語 😀", worklogs[3].Comment);
      Assert.Equal(300, worklogs[4].Comment?.Length);

      PushReport second = await PushWithoutErrorAsync(day);
      Assert.All(second.Rows, row => Assert.Equal(PushAction.Skip, row.Action));
      Assert.Equal(worklogs, await site.GetWorklogsAsync(task, day));
    }

    private async Task<PushReport> PushWithoutErrorAsync(DateOnly day) {
      PushReport report = await site.PushAsync(day);
      Assert.All(report.Rows, row => Assert.Null(row.Error));
      return report;
    }
  }
}
