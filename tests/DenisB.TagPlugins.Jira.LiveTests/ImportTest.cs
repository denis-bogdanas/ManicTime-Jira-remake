using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.LiveTests.Support;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Finkit.ManicTime.Common.TagSources;
using Xunit;

namespace DenisB.TagPlugins.Jira.LiveTests {
  /// <summary>Live tests of the import.</summary>
  public class ImportTest(LiveSite site) {
    [Fact]
    [Case("T4-3")]
    public async Task ImportsTheTasksOfTheUser() {
      site.StartOnNewDay();
      await using LiveTask mine = await site.CreateTaskAsync(isAssignedToMe: true);
      await using LiveTask other = await site.CreateTaskAsync();
      JiraTagSourceSettings settings = site.Settings with { IssuesAssignedOption = IssuesAssignedOption.Assigned };
      await site.WaitUntilFoundAsync(IssueQuery.Create(settings), mine.Key);

      IReadOnlyList<TagSourceItem> items = await site.Import.LoadAsync(
          site.ConnectionId, settings, CancellationToken.None);

      Assert.Contains(items, item => item.Tags[1].StartsWith(mine.Tag + " "));
      Assert.DoesNotContain(items, item => item.Tags[1].StartsWith(other.Tag + " "));
    }

    [Fact]
    [Case("T4-5")]
    [Case("T4-8")]
    public async Task ImportsAllPagesOfAllProjects() {
      site.StartOnNewDay();
      JiraTagSourceSettings settings = site.Settings with { IssuesAssignedOption = IssuesAssignedOption.All };
      string query = IssueQuery.Create(settings);
      Assert.Equal("project is not EMPTY ORDER BY createdDate DESC", query);
      JiraIssuePage first = await site.Client.SearchIssuesAsync(query, null, CancellationToken.None);
      Assert.True(first.NextPageToken != null, "The test needs a site with more than 100 tasks.");
      // A task that was deleted a moment ago leaves a gap in the page.
      await site.WaitForSearchAsync(query, page => page.Issues.Count == 100);
      int count = await site.Client.CountIssuesAsync(query, CancellationToken.None);
      site.Http.Clear();

      IReadOnlyList<TagSourceItem> items = await site.Import.LoadAsync(
          site.ConnectionId, settings, CancellationToken.None);

      Assert.Equal(count, items.Count);
      Assert.Equal(items.Count, items.Select(item => item.Tags[1]).Distinct().Count());
      Assert.All(site.Http.Calls, call => Assert.Equal("POST /rest/api/3/search/jql 200", call));
      Assert.Equal((count + 99) / 100, site.Http.Calls.Count);
    }
  }
}
