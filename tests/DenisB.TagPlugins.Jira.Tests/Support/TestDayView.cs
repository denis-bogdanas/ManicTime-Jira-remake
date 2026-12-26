using System;
using DenisB.TagPlugins.Jira.SaveWork;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>A Day view that shows the day that the test sets.</summary>
  public class TestDayView : IDayView {
    /// <summary>The day, or null when it cannot be read.</summary>
    public DateOnly? Day { get; set; }

    /// <inheritdoc />
    public DateOnly? GetDay() => Day;
  }
}
