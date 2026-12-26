using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests {
  /// <summary>Tests of what the plugin writes to the log about its work.</summary>
  public sealed class ActivityLogTest : IDisposable {
    private readonly PushStub _push = new();
    private readonly CloudStub _cloud;

    public ActivityLogTest() {
      _cloud = _push.Cloud;
      // The token comes due, so the requests include a refresh.
      _push.Connect((PushStub.Settings with { IsDetailedLogEnabled = true }).WithCredentials(
          CloudStub.Credentials with { ExpiresAt = CloudStub.Start.UtcDateTime }));
    }

    public void Dispose() => _push.Dispose();

    [Fact]
    [Case("T8-3")]
    public async Task HoldsTheQueriesTheRequestsAndTheDecisions() {
      _push.Worklog("PAY-1", "9:00", 30).Worklog("PAY-1", "10:00", 30);
      _push.Tag("9:00", "9:30", null, "#PAY-1").Tag("11:00", "11:30", null, "#APP-1");
      await ImportAsync();
      await _push.PushAsync();

      string[] lines = [.. _cloud.Log.GetLines(LogLevel.Information)];
      Assert.Equal(
          _cloud.Http.Requests.Select(request => $"Request: {request.Method} {request.Path}"),
          lines.Where(line => line.StartsWith("Request: "))
              .Select(line => line.Replace(_cloud.Http.Endpoints.ApiUrl, "").Split('?')[0]));
      Assert.Equal(
          _cloud.Http.RequestsTo(HttpMethod.Post, PushStub.SearchPath)
              .Select(request => "JQL: " + PushStub.GetQuery(request)),
          lines.Where(line => line.StartsWith("JQL: ")));
      Assert.Equal(
          [
            "Push: Delete PAY-1 2026-01-08",
            "Push: Skip PAY-1 2026-01-08 AlreadySaved",
            "Push: Add APP-1 2026-01-08",
          ],
          lines.Where(line => line.StartsWith("Push: ")));
      string[] secrets = ["stored-access", "stored-refresh", "new-access", "new-refresh", "secret"];
      Assert.DoesNotContain(lines, line => secrets.Any(line.Contains));
    }

    [Fact]
    [Case("T8-4")]
    public async Task HoldsNothingWhileTheSwitchIsOff() {
      _cloud.Connections.Update(
          _push.Connection.Id, settings => settings with { IsDetailedLogEnabled = false });
      _push.Tag("9:00", "9:30", null, "#PAY-1");
      await ImportAsync();
      await _push.PushAsync();
      Assert.StartsWith("AddWorklog", Assert.Single(_cloud.Log.GetLines(LogLevel.Information)));
    }

    [Fact]
    [Case("T8-3")]
    public void RemovesATokenFromAUrl() {
      using var request = new HttpRequestMessage(
          HttpMethod.Get, "https://jira.example.com/tempo?tempoApiToken=abc&from=1&Token=def");
      _cloud.ActivityLog.WriteRequest(request);
      Assert.Equal(
          "Request: GET https://jira.example.com/tempo?tempoApiToken=(removed)&from=1&Token=(removed)",
          Assert.Single(_cloud.Log.GetLines(LogLevel.Information)));
    }

    private Task ImportAsync() {
      _cloud.Http.On(HttpMethod.Post, PushStub.SearchPath, IsImport).Reply(200, PushStub.CreatePage(null));
      var import = new TaskImport(_cloud.ClientFactory, _cloud.Log.CreateLogger<TaskImport>());
      return import.LoadAsync(_push.Connection.Id, _push.Connection.Settings, CancellationToken.None);
    }

    private static bool IsImport(RecordedRequest request) {
      return !PushStub.IsKeyLookup(request) && !PushStub.IsWorklogSearch(request);
    }
  }
}
