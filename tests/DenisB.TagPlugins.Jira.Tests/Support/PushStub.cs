using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>
  /// A site with worklogs behind a <see cref="CloudStub"/>, a tag timeline, and the push between them. The key lookup
  /// returns every issue that it is asked for, without the keys of <see cref="UnknownKeys"/>.
  /// </summary>
  public sealed class PushStub : IDisposable {
    /// <summary>The path of the search for issues.</summary>
    public const string SearchPath = CloudStub.Site + "/rest/api/3/search/jql";

    /// <summary>The first day of a range.</summary>
    public static readonly DateOnly Day = new(2026, 1, 8);

    public PushStub() {
      Connection = Cloud.Store.Add("Jira", Settings);
      Push = new WorkPush(Timeline, Cloud.Connections, Cloud.ClientFactory);
      Cloud.Http.On(HttpMethod.Post, SearchPath, IsKeyLookup).Reply(AnswerKeyLookup);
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

    private StubAnswer AnswerKeyLookup(RecordedRequest request) {
      string list = Regex.Match(GetQuery(request), @"^issue in \((.*?)\)").Groups[1].Value;
      IEnumerable<string> keys = list.Split(", ").Select(key => key.Trim('\'').ToUpperInvariant());
      return new StubAnswer(200, CreatePage(null, [.. keys.Where(key => !UnknownKeys.Contains(key))]));
    }
  }
}
