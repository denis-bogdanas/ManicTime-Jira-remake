using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>
  /// The tags that name a task. Such a tag starts with <c>#</c> and the key of the task, and any text may follow. Other
  /// tags that start with <c>#</c> have no meaning for the plugin.
  /// </summary>
  public static partial class TaskTag {
    /// <summary>Returns the key in each tag that names a task.</summary>
    public static IReadOnlyList<string> FindKeys(IEnumerable<string> tags) {
      return [
        .. from tag in tags
           let match = Pattern().Match(tag)
           where match.Success
           select match.Groups[1].Value,
      ];
    }

    [GeneratedRegex(@"^#([A-Za-z][A-Za-z0-9_]*-[0-9]+)(?:\s|$)")]
    private static partial Regex Pattern();
  }
}
