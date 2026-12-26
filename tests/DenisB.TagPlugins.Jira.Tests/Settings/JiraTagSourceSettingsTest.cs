using System;
using System.Collections.Generic;
using System.Linq;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Finkit.ManicTime.Shared.TimeSheet;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Settings {
  /// <summary>Tests of <see cref="JiraTagSourceSettings"/> and of its stored form.</summary>
  public class JiraTagSourceSettingsTest {
    private static readonly DateTime _utcDay = new(2026, 1, 4, 22, 0, 0, DateTimeKind.Utc);

    [Fact]
    [Case("T1.4-1")]
    public void EveryFieldSurvivesTheStore() {
      var settings = new JiraTagSourceSettings {
        Url = "https://jira.example.com",
        Username = "user",
        Password = "encrypted",
        TempoToken = "tempo",
        IsTempoEnabled = true,
        ProjectModelItems = [new ProjectItem("TEST", "Test"), new ProjectItem("DEMO", "Demo")],
        IssueStatusesModelItems = [new IssueStatusItem("3", "In Progress")],
        IssuesAssignedOption = IssuesAssignedOption.All,
        LastWorkUpdateFrom = _utcDay,
        LastWorkUpdateTo = _utcDay.AddDays(1),
        EnableRounding = true,
        NeverRoundToZero = true,
        RoundingPrecisionInMinutes = 15,
        RoundingOption = RoundingOption.Bottom,
        GroupByOption = GroupByOption.None,
        AccessToken = "access",
        RefreshToken = "refresh",
        CloudId = "cloud",
        ExpiresAt = _utcDay.AddMilliseconds(123.4567),
      };
      var store = new TestConnectionStore();

      store.Add("Jira", settings);

      JiraTagSourceSettings loaded = store.GetConnections().Single().Settings;
      Assert.Equal(settings.ProjectModelItems, loaded.ProjectModelItems);
      Assert.Equal(settings.IssueStatusesModelItems, loaded.IssueStatusesModelItems);
      Assert.Equal(DateTimeKind.Utc, loaded.ExpiresAt.Kind);
      Assert.Equal(DateTimeKind.Utc, loaded.LastWorkUpdateFrom!.Value.Kind);
      Assert.Equal(
          settings,
          loaded with {
            ProjectModelItems = settings.ProjectModelItems,
            IssueStatusesModelItems = settings.IssueStatusesModelItems,
          });
    }

    [Fact]
    [Case("T1.4-1")]
    public void TheStoredFormHasCamelCaseNamesUtcDatesAndNoEmptyFields() {
      IDictionary<string, object?> stored = Store(
          new JiraTagSourceSettings { LastWorkUpdateFrom = _utcDay, ProjectModelItems = [new("TEST", "Test")] });

      Assert.Equal("2026-01-04T22:00:00Z", stored["lastWorkUpdateFrom"]);
      var project = (IDictionary<string, object?>)Assert.Single((List<object>)stored["projectModelItems"]!);
      Assert.Equal("TEST", project["key"]);
      Assert.Equal("Test", project["projectName"]);
      Assert.Equal(
          [
            "enableRounding",
            "expiresAt",
            "groupByOption",
            "isDetailedLogEnabled",
            "isTempoEnabled",
            "issuesAssignedOption",
            "lastWorkUpdateFrom",
            "neverRoundToZero",
            "projectModelItems",
            "roundingOption",
            "roundingPrecisionInMinutes",
          ],
          stored.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    [Case("T1.4-1")]
    public void TheOptionsAreStoredAsNumbers() {
      Assert.Equal(
          [0L, 1L],
          new[] { IssuesAssignedOption.Assigned, IssuesAssignedOption.All }
              .Select(
                value => Store(new JiraTagSourceSettings { IssuesAssignedOption = value })["issuesAssignedOption"]));
      Assert.Equal(
          [0L, 1L, 2L],
          new[] { RoundingOption.Nearest, RoundingOption.Top, RoundingOption.Bottom }
              .Select(value => Store(new JiraTagSourceSettings { RoundingOption = value })["roundingOption"]));
      Assert.Equal(
          [0L, 1L, 2L, 3L],
          new[] {
            GroupByOption.DayTagNote,
            GroupByOption.DayTagCombinedNotes,
            GroupByOption.DayTagWithoutNotes,
            GroupByOption.None,
          }.Select(value => Store(new JiraTagSourceSettings { GroupByOption = value })["groupByOption"]));
    }

    [Fact]
    [Case("T1.4-4")]
    public void ANewConnectionHasTheDefaultOptions() {
      var settings = new JiraTagSourceSettings();

      Assert.Equal(IssuesAssignedOption.Assigned, settings.IssuesAssignedOption);
      Assert.False(settings.EnableRounding);
      Assert.False(settings.IsDetailedLogEnabled);
      Assert.Equal(GroupByOption.DayTagNote, settings.GroupByOption);
      Assert.Null(settings.LastWorkUpdateFrom);
      Assert.Null(settings.LastWorkUpdateTo);
    }

    [Fact]
    public void ACloudConnectionIsStoredWithoutPassword() {
      var store = new TestConnectionStore();
      var connections = new JiraConnections(store);
      int cloudId = store.Add("Cloud", new JiraTagSourceSettings { CloudId = "cloud" }).Id;
      int serverId = store.Add("Server", new JiraTagSourceSettings()).Id;

      connections.Update(cloudId, settings => settings with { Url = "u", Password = "p", Username = "account" });
      connections.Update(serverId, settings => settings with { Url = "u", Password = "p", Username = "name" });

      JiraTagSourceSettings cloud = connections.Get(cloudId).Settings;
      Assert.Equal(("u", null, "account"), (cloud.Url, cloud.Password, cloud.Username));
      JiraTagSourceSettings server = connections.Get(serverId).Settings;
      Assert.Equal(("u", "p", "name"), (server.Url, server.Password, server.Username));
    }

    private static IDictionary<string, object?> Store(JiraTagSourceSettings settings) {
      var store = new TestConnectionStore();
      return store.GetStoredSettings(store.Add("Jira", settings).Id);
    }
  }
}
