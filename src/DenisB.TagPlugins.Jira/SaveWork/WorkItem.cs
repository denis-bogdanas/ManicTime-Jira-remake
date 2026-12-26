using System;
using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>A piece of work that a push saves as one worklog.</summary>
  /// <param name="Start">The start in the time zone of the machine.</param>
  /// <param name="Duration">The duration.</param>
  /// <param name="TaskKeys">The keys of the tasks that the tags name. Only work on one task can be saved.</param>
  /// <param name="Note">The note, or null.</param>
  /// <param name="Tags">The tags of the tag entry.</param>
  public record WorkItem(
      DateTime Start,
      TimeSpan Duration,
      IReadOnlyList<string> TaskKeys,
      string? Note,
      IReadOnlyList<string> Tags) {
    /// <summary>The key of the task, or all keys separated by commas.</summary>
    public string TaskKey => string.Join(", ", TaskKeys);

    /// <summary>Why the push creates no worklog, or null when it does.</summary>
    public SkipReason? SkipReason { get; init; }
  }
}
