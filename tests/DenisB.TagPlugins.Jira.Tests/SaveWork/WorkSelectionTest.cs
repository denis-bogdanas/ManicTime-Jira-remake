using System;
using System.Collections.Generic;
using System.Linq;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.SaveWork {
  /// <summary>Tests of the choice of the tag entries that a push saves.</summary>
  public class WorkSelectionTest {
    private static readonly DateOnly _day = PushStub.Day;

    [Fact]
    [Case("T5.3-1")]
    public void SplitsAnEntryPerDay() {
      TagEntry entry = CreateEntry("23:30", "48:30", "#PAY-1");
      IReadOnlyList<WorkItem> items = Select([entry], days: 3);
      Assert.Equal(
          [PushStub.ToTime("23:30"), PushStub.ToTime("24:00"), PushStub.ToTime("48:00")],
          items.Select(item => item.Start));
      Assert.Equal([1800, 86400, 1800], items.Select(item => (int)item.Duration.TotalSeconds));

      Assert.Equal(PushStub.ToTime("23:30"), Assert.Single(Select([entry])).Start);
      Assert.Empty(WorkSelection.Select([entry], [], _day.AddDays(-1), _day.AddDays(-1)));
    }

    [Theory]
    [Case("T5.3-16")]
    [InlineData("23:00", "24:00", 3600)]
    [InlineData("0:00", "24:00", 86400)]
    [InlineData("9:00", "9:00:01", 1)]
    [InlineData("9:00", "9:00")]
    [InlineData("24:00", "24:00")]
    public void LeavesOutAPartWithoutDuration(string start, string end, params int[] seconds) {
      IReadOnlyList<WorkItem> items = Select([CreateEntry(start, end, "#PAY-1")], days: 2);
      Assert.Equal(seconds, items.Select(item => (int)item.Duration.TotalSeconds));
    }

    [Theory]
    [Case("T5.3-2")]
    [InlineData("", "")]
    [InlineData("PAY-1", "#PAY-1 text")]
    [InlineData("PAY-1", "Payments", "#PAY-1 \"Summary - with a dash\"")]
    [InlineData("pay-1", "#pay-1")]
    [InlineData("PAY-1 PAY-2", "#PAY-1", "#PAY-2")]
    [InlineData("PAY-1", "#PAY-1", "#urgent", "#work-life")]
    [InlineData("A_2B-10", "#A_2B-10")]
    [InlineData("", "#nokey")]
    [InlineData("", "PAY-1")]
    [InlineData("", "#PAY-1x")]
    [InlineData("", "#PAY-")]
    [InlineData("", "# PAY-1")]
    public void ReadsTheKeysFromTheJiraTags(string keys, params string[] tags) {
      Assert.Equal(keys, string.Join(" ", TaskTag.FindKeys(tags)));
    }

    [Fact]
    [Case("T5.3-3")]
    public void TakesOnlyEntriesWithTheStartingTags() {
      TagEntry[] entries = [
        CreateEntry("9:00", "9:30", "client", "Work", "#PAY-1"),
        CreateEntry("10:00", "10:30", "Client", "#PAY-2"),
        CreateEntry("11:00", "11:30", "#PAY-3"),
      ];
      Assert.Equal(["PAY-1", "PAY-2"], Select(entries, startingTags: ["Client"]).Select(item => item.TaskKey));
      Assert.Equal(["PAY-1"], Select(entries, startingTags: ["Client", "work"]).Select(item => item.TaskKey));
    }

    [Fact]
    [Case("T5.3-5")]
    [Case("T5.3-9")]
    public void OrdersByDayAndThenByProject() {
      WorkItem[] items = [
        .. Select(
            [
              CreateEntry("8:00", "8:30", "Other", "#OTH-1"),
              CreateEntry("8:30", "9:00", "#PAY-8", "#PAY-9"),
              CreateEntry("9:00", "9:30", "App", "#app-1"),
              CreateEntry("10:00", "10:30", "payments", "#PAY-1"),
              CreateEntry("11:00", "11:30", "App", "#PAY-2"),
              CreateEntry("12:00", "12:30", "#ALL-1"),
              CreateEntry("33:00", "33:30", "Payments", "#PAY-3"),
            ],
            days: 2),
      ];
      ProjectItem[] projects = [new ProjectItem("Pay", "Payments"), new ProjectItem("APP", "App")];
      Assert.Equal(
          ["PAY-1", "PAY-2", "app-1", "OTH-1", "PAY-8, PAY-9", "ALL-1", "PAY-3"],
          WorkSelection.Order(items, projects).Select(item => item.TaskKey));
      Assert.Equal(
          ["ALL-1", "app-1", "OTH-1", "PAY-1", "PAY-2", "PAY-8, PAY-9", "PAY-3"],
          WorkSelection.Order(items, []).Select(item => item.TaskKey));
    }

    private static TagEntry CreateEntry(string start, string end, params string[] tags) {
      return new TagEntry(PushStub.ToTime(start), PushStub.ToTime(end), tags, null);
    }

    private static IReadOnlyList<WorkItem> Select(
        IEnumerable<TagEntry> entries, int days = 1, params string[] startingTags) {
      return WorkSelection.Select(entries, startingTags, _day, _day.AddDays(days - 1));
    }
  }
}
