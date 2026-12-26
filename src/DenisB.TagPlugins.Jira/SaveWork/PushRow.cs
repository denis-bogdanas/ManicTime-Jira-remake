using System;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>One line of the report of a push.</summary>
  /// <param name="Day">The day of the work.</param>
  /// <param name="TaskKey">The key of the task, or several keys separated by commas.</param>
  /// <param name="Duration">The duration of the work.</param>
  /// <param name="Note">The note, or null.</param>
  /// <param name="Action">What the push did.</param>
  public record PushRow(DateOnly Day, string TaskKey, TimeSpan Duration, string? Note, PushAction Action) {
    /// <summary>Why the push created nothing. It is null for the other actions.</summary>
    public SkipReason? SkipReason { get; init; }

    /// <summary>The error of the action, or null when it succeeded.</summary>
    public Exception? Error { get; init; }
  }
}
