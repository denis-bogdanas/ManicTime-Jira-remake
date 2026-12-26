using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>One page of the issues that a query finds.</summary>
  /// <param name="Issues">The issues.</param>
  /// <param name="NextPageToken">The token of the next page, or null on the last page.</param>
  public record JiraIssuePage(IReadOnlyList<JiraIssue> Issues, string? NextPageToken);
}
