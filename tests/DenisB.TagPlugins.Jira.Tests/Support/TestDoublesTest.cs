using System;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Checks the objects that take the place of the clock, the tag timeline and the settings store.</summary>
  public class TestDoublesTest {
    private static readonly DateTimeOffset _now = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AWaitOfTwoMinutesEndsWhenTheTestMovesTheClock() {
      var clock = new TestTimeProvider(_now);
      Task wait = Task.Delay(TimeSpan.FromMinutes(2), clock, TestContext.Current.CancellationToken);

      clock.Advance(TimeSpan.FromSeconds(119));
      Assert.False(wait.IsCompleted);
      clock.Advance(TimeSpan.FromSeconds(1));

      await wait;
      Assert.Equal(_now.AddMinutes(2), clock.GetUtcNow());
    }

    [Fact]
    public async Task TheTimelineReturnsTheEntriesOfTheTest() {
      DateTime day = _now.Date;
      ITagTimeline timeline = new TestTagTimeline()
          .Add(day.AddHours(9), day.AddHours(10), "a note", "TEST-1", "Jira")
          .Add(day.AddHours(30), day.AddHours(31), null, "TEST-2");

      TagEntry entry = Assert.Single(
          await timeline.GetEntriesAsync(day, day.AddDays(1), TestContext.Current.CancellationToken));

      Assert.Equal(day.AddHours(9), entry.Start);
      Assert.Equal(day.AddHours(10), entry.End);
      Assert.Equal(["TEST-1", "Jira"], entry.Tags);
      Assert.Equal("a note", entry.Note);
    }

    [Fact]
    public void TheStoreReturnsWhatWasSaved() {
      var store = new TestConnectionStore();
      JiraConnection connection = store.Add("Jira", new SampleSettings { Text = "before" });

      store.Save(connection with { Settings = new SampleSettings { Text = "after" } });

      JiraConnection saved = Assert.Single(store.GetConnections());
      Assert.Equal("after", Assert.IsType<SampleSettings>(saved.Settings).Text);
      Assert.Equal("after", store.GetStoredSettings(connection.Id)["text"]);
    }

    /// <summary>Settings of a sample connection.</summary>
    private sealed class SampleSettings : ITagSourceSettings {
      public string? Text { get; set; }
    }
  }
}
