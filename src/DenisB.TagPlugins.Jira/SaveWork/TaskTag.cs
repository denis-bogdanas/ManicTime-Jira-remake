using System;
using System.Collections.Generic;
using System.Linq;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Reads the key of a task from the tags of a tag entry.</summary>
  public static class TaskTag {
    /// <summary>
    /// Returns the key in the only tag that starts with <c>#</c>, or null when there is no such tag, more than one, or
    /// one that names no task. The key is the first word of the tag, so the text after it does not matter.
    /// </summary>
    public static string? FindKey(IReadOnlyList<string> tags) {
      string[] words = [.. tags.Where(tag => tag.StartsWith('#')).Select(tag => tag.Split(' ')[0])];
      return words.Length == 1 && words[0].Contains('-', StringComparison.Ordinal) ? words[0][1..] : null;
    }
  }
}
