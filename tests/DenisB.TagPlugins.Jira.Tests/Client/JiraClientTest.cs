using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Tests.Support;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Client {
  /// <summary>Tests of the Jira REST calls.</summary>
  public sealed class JiraClientTest : IDisposable {
    private const string _worklogs = CloudStub.Site + "/rest/api/2/issue/TEST-1/worklog";

    private readonly CloudStub _cloud = new();
    private readonly JiraClient _client;

    public JiraClientTest() {
      _client = _cloud.ClientFactory.Create(new HeldCredentials(CloudStub.Credentials));
    }

    public void Dispose() => _cloud.Dispose();

    [Fact]
    public async Task ReadsTheUser() {
      Assert.Equal(new JiraUser("account-1", "Etc/UTC"), await _client.GetMyselfAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReadsTheWorklogsOfAnIssue() {
      _cloud.Http.On(HttpMethod.Get, _worklogs).Reply(200, """
          {"startAt":0,"maxResults":5000,"total":1,"worklogs":[{"id":"7","author":{"accountId":"account-1"},
          "started":"2026-01-05T10:00:00.000+0100","timeSpentSeconds":600,"comment":"note"}]}
          """);

      JiraWorklog worklog = Assert.Single(await ReadWorklogsAsync());
      Assert.Equal(
          new JiraWorklog(
              "7",
              new JiraUser("account-1"),
              new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.FromHours(1)),
              600,
              "note"),
          worklog);
    }

    [Fact]
    public async Task TakesAMissingIssueForAnIssueWithoutWorklogs() {
      _cloud.Http.On(HttpMethod.Get, _worklogs).Reply(404, "{}");
      Assert.Empty(await ReadWorklogsAsync());
    }

    [Fact]
    [Case("T8-1")]
    public async Task LogsEachWorklogThatItCreates() {
      _cloud.Http.On(HttpMethod.Post, _worklogs).Reply(201, "{}");
      await _client.AddWorklogAsync("TEST-1", CloudStub.Start, 600, "note", CancellationToken.None);
      Assert.Equal(
          """
          AddWorklog{"issue":"TEST-1","worklog":{"timeSpentSeconds":600.0,"started":"2026-01-05T09:00:00.000+0000",
          "comment":"note"},"isTempoEnabled":false,"isCloud":true}
          """.ReplaceLineEndings(""),
          Assert.Single(_cloud.Log.GetLines(LogLevel.Information)));
    }

    [Fact]
    public async Task DeletesAWorklogAlsoWhenItIsGone() {
      _cloud.Http.On(HttpMethod.Delete, _worklogs + "/7").Reply(204).Reply(404, "{}").Reply(500, "broken");
      await _client.DeleteWorklogAsync("TEST-1", "7", CancellationToken.None);
      await _client.DeleteWorklogAsync("TEST-1", "7", CancellationToken.None);
      await Assert.ThrowsAsync<JiraApiException>(
          () => _client.DeleteWorklogAsync("TEST-1", "7", CancellationToken.None));
    }

    [Fact]
    public void WritesATimeWithAnOffsetWithoutAColon() {
      var time = new DateTimeOffset(2026, 1, 5, 9, 0, 0, 5, new TimeSpan(-3, -30, 0));
      Assert.Equal("2026-01-05T09:00:00.005-0330", JiraTimeConverter.Format(time));
    }

    private async Task<IReadOnlyList<JiraWorklog>> ReadWorklogsAsync() {
      return (await _client.GetWorklogsAsync(
          "TEST-1", CloudStub.Start, CloudStub.Start.AddDays(1), 0, CancellationToken.None)).Worklogs;
    }
  }
}
