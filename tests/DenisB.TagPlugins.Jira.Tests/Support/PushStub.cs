using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>
  /// A site with worklogs behind a <see cref="CloudStub"/>, a tag timeline, and the push between them. The key lookup
  /// returns every issue that it is asked for, without the keys of <see cref="UnknownKeys"/>.
  /// </summary>
  public sealed class PushStub : IDisposable {
    /// <summary>The path of the search for issues.</summary>
    public const string SearchPath = CloudStub.Site + "/rest/api/3/search/jql";

    private const string _issuePath = CloudStub.Site + "/rest/api/2/issue/";

    /// <summary>The first day of a range.</summary>
    public static readonly DateOnly Day = new(2026, 1, 8);

    private readonly List<SiteWorklog> _worklogs = [];
    private int _nextId = 100;

    public PushStub() {
      Connection = Cloud.Store.Add("Jira", Settings);
      Push = new WorkPush(
        Timeline,
        Cloud.Connections,
        Cloud.ClientFactory,
        Cloud.ActivityLog,
        Cloud.Log.CreateLogger<WorkPush>());
      Cloud.Http.On(HttpMethod.Post, SearchPath, IsKeyLookup).Reply(AnswerKeyLookup);
      Cloud.Http.On(HttpMethod.Post, SearchPath, IsWorklogSearch).Reply(AnswerWorklogSearch);
      Cloud.Http.On(HttpMethod.Get, _issuePath + "*").Reply(AnswerWorklogRead);
      Cloud.Http.On(HttpMethod.Post, _issuePath + "*").Reply(AddWorklog);
      Cloud.Http.On(HttpMethod.Delete, _issuePath + "*").Reply(DeleteWorklog);
    }

    /// <summary>The settings of the connection.</summary>
    public static JiraTagSourceSettings Settings { get; } =
        new JiraTagSourceSettings().WithCredentials(CloudStub.Credentials) with {
          ProjectModelItems = [new ProjectItem("PAY", "Payments"), new ProjectItem("APP", "App")],
          IssueStatusesModelItems = [],
        };

    /// <summary>The stub in the place of Atlassian.</summary>
    public CloudStub Cloud { get; } = new();

    /// <summary>The connection of the push.</summary>
    public JiraConnection Connection { get; private set; }

    /// <summary>The tag timeline.</summary>
    public TestTagTimeline Timeline { get; } = new();

    /// <summary>The push.</summary>
    public WorkPush Push { get; }

    /// <summary>The keys that the key lookup does not return.</summary>
    public ISet<string> UnknownKeys { get; } = new HashSet<string>();

    /// <summary>The key lookups that the site received.</summary>
    public IReadOnlyList<RecordedRequest> KeyLookups => [
      .. Cloud.Http.RequestsTo(HttpMethod.Post, SearchPath).Where(IsKeyLookup),
    ];

    /// <summary>The requests to change worklogs, such as <c>POST PAY-1</c> and <c>DELETE PAY-1/100</c>.</summary>
    public IReadOnlyList<string> Writes => [
      .. Cloud.Http.Requests
          .Where(request => request.Path.StartsWith(_issuePath) && request.Method != "GET")
          .Select(request => $"{request.Method} {request.Path[_issuePath.Length..].Replace("/worklog", "")}"),
    ];

    /// <summary>
    /// The worklogs of the site, in the order in which they were added, such as <c>PAY-1 09:00 60 note</c>. The time
    /// counts from the first day of the range as in <see cref="Tag"/>, and the duration is in minutes.
    /// </summary>
    public IReadOnlyList<string> Worklogs => [
      .. _worklogs.Select(worklog => {
        TimeSpan start = worklog.Started.DateTime - ToTime("0:00");
        string time = $"{Math.Floor(start.TotalHours):00}:{start.Minutes:00}";
        return $"{worklog.Key} {time} {worklog.Seconds / 60} {worklog.Comment}".Trim();
      }),
    ];

    /// <summary>Returns the path of the worklogs of an issue.</summary>
    public static string GetWorklogPath(string key) => $"{_issuePath}{key}/worklog";

    /// <summary>Adds a worklog to the site.</summary>
    public PushStub Worklog(string key, string start, int minutes, string? comment = null, string user = "account-1") {
      var started = new DateTimeOffset(ToTime(start), TimeSpan.Zero);
      _worklogs.Add(new SiteWorklog(_nextId++, key, user, started, minutes * 60, comment));
      return this;
    }

    /// <summary>Tells whether a request looks for the issues with worklogs of the user.</summary>
    public static bool IsWorklogSearch(RecordedRequest request) => GetQuery(request).StartsWith("worklogAuthor");

    /// <summary>Tells whether a request looks up the issues of the tag entries.</summary>
    public static bool IsKeyLookup(RecordedRequest request) => GetQuery(request).StartsWith("issue in");

    /// <summary>Returns the JQL query of a search.</summary>
    public static string GetQuery(RecordedRequest request) => (string)request.Json["jql"]!;

    /// <summary>Returns the answer to a search that finds issues.</summary>
    public static string CreatePage(string? nextPageToken, params string[] keys) {
      IEnumerable<string> issues = keys.Select(key => $$"""
          { "key": "{{key}}", "fields": { "summary": "One", "project": { "key": "PAY", "name": "Payments" } } }
          """);
      string token = nextPageToken == null ? "" : $"\"nextPageToken\":\"{nextPageToken}\",";
      return $"{{{token}\"issues\":[{string.Join(",", issues)}]}}";
    }

    /// <summary>Replaces the connection by one with other settings.</summary>
    public void Connect(JiraTagSourceSettings settings, params string[] startingTags) {
      Cloud.Store.Remove(Connection.Id);
      Connection = Cloud.Store.Add("Jira", settings, startingTags);
    }

    /// <summary>
    /// Adds a tag entry. The times have the form <c>9:00</c> and count from the first day of the range, so a time from
    /// <c>24:00</c> on lies on a later day.
    /// </summary>
    public PushStub Tag(string start, string end, string? note, params string[] tags) {
      Timeline.Add(ToTime(start), ToTime(end), note, tags);
      return this;
    }

    /// <summary>Returns the time of a text such as <c>9:00</c> on the first day of the range.</summary>
    public static DateTime ToTime(string text) {
      string[] parts = text.Split(':');
      return Day.ToDateTime(TimeOnly.MinValue)
          .AddHours(int.Parse(parts[0]))
          .AddMinutes(int.Parse(parts[1]))
          .AddSeconds(parts.Length > 2 ? double.Parse(parts[2]) : 0);
    }

    /// <summary>Pushes a number of days from <see cref="Day"/> on.</summary>
    public Task<PushReport> PushAsync(int days = 1) {
      return Push.PushAsync(Connection.Id, Day, Day.AddDays(days - 1), TestContext.Current.CancellationToken);
    }

    /// <inheritdoc />
    public void Dispose() => Cloud.Dispose();

    private static string GetKey(RecordedRequest request) => request.Path[_issuePath.Length..].Split('/')[0];

    private StubAnswer AnswerWorklogSearch(RecordedRequest request) {
      return new StubAnswer(200, CreatePage(null, [.. _worklogs.Select(worklog => worklog.Key).Distinct()]));
    }

    private StubAnswer AnswerWorklogRead(RecordedRequest request) {
      long after = long.Parse(request.Query["startedAfter"]);
      long before = long.Parse(request.Query["startedBefore"]);
      SiteWorklog[] found = [
        .. from worklog in _worklogs
           let time = worklog.Started.ToUnixTimeMilliseconds()
           where IsKey(worklog, request) && time > after && time < before
           select worklog,
      ];
      var worklogs = found.Select(worklog => new {
        id = worklog.Id.ToString(),
        author = new { accountId = worklog.User },
        started = JiraTimeConverter.Format(worklog.Started),
        timeSpentSeconds = worklog.Seconds,
        comment = worklog.Comment,
      });
      return new StubAnswer(200, JsonSerializer.Serialize(new { worklogs, total = found.Length }));
    }

    private StubAnswer AddWorklog(RecordedRequest request) {
      JsonNode body = request.Json;
      double seconds = (double)body["timeSpentSeconds"]!;
      if (seconds < 60) {
        return new StubAnswer(400, "Jira refuses less than a minute.");
      }
      _worklogs.Add(new SiteWorklog(
          _nextId++,
          GetKey(request).ToUpperInvariant(),
          "account-1",
          DateTimeOffset.Parse((string)body["started"]!),
          (int)seconds / 60 * 60,
          (string?)body["comment"]));
      return new StubAnswer(201, "{}");
    }

    private StubAnswer DeleteWorklog(RecordedRequest request) {
      string id = request.Path.Split('/')[^1];
      int count = _worklogs.RemoveAll(worklog => worklog.Id.ToString() == id && IsKey(worklog, request));
      return new StubAnswer(count == 0 ? 404 : 204);
    }

    private static bool IsKey(SiteWorklog worklog, RecordedRequest request) {
      return string.Equals(worklog.Key, GetKey(request), StringComparison.OrdinalIgnoreCase);
    }

    private StubAnswer AnswerKeyLookup(RecordedRequest request) {
      string list = Regex.Match(GetQuery(request), @"^issue in \((.*?)\)").Groups[1].Value;
      IEnumerable<string> keys = list.Split(", ").Select(key => key.Trim('\'').ToUpperInvariant());
      return new StubAnswer(200, CreatePage(null, [.. keys.Where(key => !UnknownKeys.Contains(key))]));
    }

    /// <summary>A worklog of the site.</summary>
    private sealed record SiteWorklog(
        int Id, string Key, string User, DateTimeOffset Started, int Seconds, string? Comment);
  }
}
