using System;
using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>One entry of the tag timeline.</summary>
  /// <param name="Start">The start in the time zone of the machine.</param>
  /// <param name="End">The end in the time zone of the machine.</param>
  /// <param name="Tags">The tags of the entry, in their order.</param>
  /// <param name="Note">The note, or null.</param>
  public record TagEntry(DateTime Start, DateTime End, IReadOnlyList<string> Tags, string? Note);
}
