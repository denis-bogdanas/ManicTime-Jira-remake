using System;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>The worklog that stands for a <see cref="WorkItem"/> in Jira.</summary>
  /// <param name="TaskKey">The key of the task.</param>
  /// <param name="Started">The start, with the offset of the time zone of the Jira profile.</param>
  /// <param name="Seconds">The duration in seconds. It is a number of whole minutes, as Jira keeps it.</param>
  /// <param name="Comment">The comment, or null.</param>
  public record WorklogDraft(string TaskKey, DateTimeOffset Started, int Seconds, string? Comment) {
    /// <summary>
    /// Returns the worklog of an item. It starts at the wall-clock time of the item in the time zone of the Jira
    /// profile, so the user sees the same time in Jira and in ManicTime.
    /// </summary>
    public static WorklogDraft Create(WorkItem item, TimeZoneInfo profileTimeZone) {
      var start = new DateTime(item.Start.Ticks - (item.Start.Ticks % TimeSpan.TicksPerSecond));
      return new WorklogDraft(
          item.TaskKey,
          new DateTimeOffset(start, profileTimeZone.GetUtcOffset(start)),
          60 * RoundToMinutes(item.Duration),
          RemoveBlank(item.Note));
    }

    /// <summary>Tells whether a worklog of the user in Jira equals this one.</summary>
    /// <param name="taskKey">The key of the task that holds the worklog.</param>
    /// <param name="worklog">The worklog in Jira.</param>
    public bool Equals(string taskKey, JiraWorklog worklog) {
      return string.Equals(TaskKey, taskKey, StringComparison.OrdinalIgnoreCase)
          && Started == worklog.Started
          && Seconds == worklog.TimeSpentSeconds
          && Comment == RemoveBlank(worklog.Comment);
    }

    /// <summary>
    /// Returns the nearest number of whole minutes, and at least one, because Jira refuses less than a minute. A half
    /// minute rounds up.
    /// </summary>
    private static int RoundToMinutes(TimeSpan duration) => Math.Max(1, ((int)duration.TotalSeconds + 30) / 60);

    /// <summary>Returns null for a blank text, because Jira keeps a blank comment as no comment.</summary>
    private static string? RemoveBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
  }
}
