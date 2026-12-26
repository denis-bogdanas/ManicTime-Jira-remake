using System;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>A search has more pages than the plugin reads.</summary>
  public class SearchCapException : Exception {
    /// <summary>The number of pages after which the plugin stops. A page of Jira Cloud holds 100 tasks.</summary>
    public const int MaxPages = 100;

    public SearchCapException()
        : base($"POST {JiraClient.SearchPath}: the search returned more than {100 * MaxPages:N0} tasks.") {
    }
  }
}
