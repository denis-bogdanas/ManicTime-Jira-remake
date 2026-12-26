using System;
using System.Collections.Generic;
using System.Linq;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>What a push did.</summary>
  /// <param name="HasTaskEntries">Whether the range holds a tag entry that names a task.</param>
  /// <param name="Rows">The lines, in the order in which the push processed the work.</param>
  public record PushReport(bool HasTaskEntries, IReadOnlyList<PushRow> Rows) {
    /// <summary>The first day that a canceled push did not finish, or null when the push ran to its end.</summary>
    public DateOnly? FirstUnfinishedDay { get; init; }

    /// <summary>
    /// Returns the last day up to which every day of the range is saved, or null when the first day is not. A day with
    /// a failed row is not saved, and neither is a day that the push did not finish. The answer is also null when Jira holds nothing new to tell: at least one row up to
    /// that day must stand for a worklog that the push created, deleted or found in Jira.
    /// </summary>
    public DateOnly? FindLastSavedDay(DateOnly from, DateOnly to) {
      IEnumerable<DateOnly> unsavedDays = Rows.Where(row => row.Error != null)
          .Select(row => row.Day)
          .Append(FirstUnfinishedDay ?? to.AddDays(1));
      DateOnly last = unsavedDays.Min().AddDays(-1);
      bool hasSaved = Rows.Any(row => row.Day <= last
          && (row.Action != PushAction.Skip || row.SkipReason == SkipReason.AlreadySaved));
      return last >= from && hasSaved ? last : null;
    }
  }
}
