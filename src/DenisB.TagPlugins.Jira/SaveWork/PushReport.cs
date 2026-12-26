using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>What a push did.</summary>
  /// <param name="HasTaskEntries">Whether the range holds a tag entry that names a task.</param>
  /// <param name="Rows">The lines, in the order in which the push processed the work.</param>
  public record PushReport(bool HasTaskEntries, IReadOnlyList<PushRow> Rows);
}
