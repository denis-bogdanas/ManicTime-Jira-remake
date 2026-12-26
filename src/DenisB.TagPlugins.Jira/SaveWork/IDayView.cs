using System;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>The Day view of ManicTime.</summary>
  public interface IDayView {
    /// <summary>Returns the day that the Day view shows, or null when it cannot be read.</summary>
    DateOnly? GetDay();
  }
}
