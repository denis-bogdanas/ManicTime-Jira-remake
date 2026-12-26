using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests {
  /// <summary>Tests of the query for the issues of a connection.</summary>
  public class IssueQueryTest {
    [Theory]
    [Case("T4-7")]
    [Case("T4-8")]
    [InlineData(true, true, true, "project in ('PAY') and status in (3) and assignee = 'user'")]
    [InlineData(true, true, false, "project in ('PAY') and status in (3)")]
    [InlineData(true, false, true, "project in ('PAY') and assignee = 'user'")]
    [InlineData(true, false, false, "project in ('PAY')")]
    [InlineData(false, true, true, "status in (3) and assignee = 'user'")]
    [InlineData(false, true, false, "status in (3)")]
    [InlineData(false, false, true, "assignee = 'user'")]
    [InlineData(false, false, false, "project is not EMPTY")]
    public void NamesOnlyWhatTheUserHasChosen(
        bool hasProjects, bool hasStatuses, bool isAssignedToMe, string restriction) {
      var settings = new JiraTagSourceSettings {
        Username = "user",
        ProjectModelItems = hasProjects ? [new ProjectItem("PAY", "Payments")] : [],
        IssueStatusesModelItems = hasStatuses ? [new IssueStatusItem("3", "In Progress")] : null,
        IssuesAssignedOption = isAssignedToMe ? IssuesAssignedOption.Assigned : IssuesAssignedOption.All,
      };
      Assert.Equal($"{restriction} ORDER BY createdDate DESC", IssueQuery.Create(settings));
    }
  }
}
