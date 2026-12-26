using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Finkit.ManicTime.Shared.AppSettings;
using Finkit.ManicTime.Shared.Http.HttpRequestSending;
using Microsoft.Extensions.Logging;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(DenisB.TagPlugins.Jira.LiveTests.Support.LiveSite))]
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace DenisB.TagPlugins.Jira.LiveTests.Support {
  /// <summary>
  /// The live Jira site with the code of the plugin that works on it. All tests share it. It signs in when the private
  /// file holds no good refresh token, and it writes each new token to that file.
  /// </summary>
  public sealed class LiveSite : IAsyncLifetime {
    private static readonly TimeSpan _searchTimeout = TimeSpan.FromSeconds(60);

    /// <summary>How long the search must give the awaited answer without a break.</summary>
    private static readonly TimeSpan _steadyTime = TimeSpan.FromSeconds(3);

    private readonly LiveFile _file = LiveFile.Read();
    private readonly TestConnectionStore _store = new();
    private readonly TestLog _log = new();
    private readonly JiraSignIn _signIn;
    private readonly JiraRequestSender _requestSender;
    private readonly WorkPush _push;
    private readonly List<string> _ownKeys = [];
    private readonly HashSet<string> _secrets = [];

    /// <summary>The first day that no test has used. Each run takes other days, so runs do not meet.</summary>
    private DateOnly _nextDay = new DateOnly(2031, 1, 1).AddDays(Random.Shared.Next(3000));

    public LiveSite() {
      Connections = new JiraConnections(_store);
      var activityLog = new ActivityLog(Connections, _log);
      var hostSender = new HostHttpSender(
          new HttpRequestSenderCache(_log.CreateLogger<HttpRequestSenderCache>(), new GlobalAppSettings()));
      Http = new RecordingHttpSender(new LoggedHttpSender(hostSender, activityLog));
      var accountClient = new AccountClient(OAuthApp.TasksFromJira, JiraEndpoints.Atlassian, Http);
      _signIn = new JiraSignIn(
          OAuthApp.TasksFromJira, JiraEndpoints.Atlassian, new DefaultBrowser(), accountClient, TimeProvider.System);
      _requestSender = new JiraRequestSender(
          JiraEndpoints.Atlassian,
          Http,
          new TokenRefresher(accountClient, TimeProvider.System, _log.CreateLogger<TokenRefresher>()),
          TimeProvider.System);
      var clientFactory = new JiraClientFactory(
          _requestSender, Connections, activityLog, _log.CreateLogger<JiraClient>());
      Import = new TaskImport(clientFactory, _log.CreateLogger<TaskImport>());
      _push = new WorkPush(Timeline, Connections, clientFactory, activityLog, _log.CreateLogger<WorkPush>());
      var settings = new JiraTagSourceSettings { IsDetailedLogEnabled = true };
      ConnectionId = _store.Add("Live", settings.WithCredentials(ReadCredentials())).Id;
      Client = clientFactory.Create(ConnectionId);
      _store.Saved += connection => WriteTokens(connection.Settings.GetCredentials());
      WriteTokens(Credentials);
    }

    /// <summary>The requests.</summary>
    public RecordingHttpSender Http { get; }

    /// <summary>The stored connections.</summary>
    public JiraConnections Connections { get; }

    /// <summary>The id of the connection to the site.</summary>
    public int ConnectionId { get; }

    /// <summary>The settings of the connection.</summary>
    public JiraTagSourceSettings Settings => Connections.Get(ConnectionId).Settings;

    /// <summary>The credentials of the connection.</summary>
    public JiraCredentials Credentials => Settings.GetCredentials();

    /// <summary>The tag timeline.</summary>
    public TestTagTimeline Timeline { get; } = new();

    /// <summary>The import.</summary>
    public TaskImport Import { get; }

    /// <summary>The client of the connection.</summary>
    public JiraClient Client { get; }

    /// <summary>The user of the connection.</summary>
    public JiraUser User { get; private set; } = new("");

    /// <inheritdoc />
    public async ValueTask InitializeAsync() {
      try {
        User = await Client.GetMyselfAsync(CancellationToken.None);
      } catch (SignInRequiredException) {
        await Console.Out.WriteLineAsync("Approve the plugin in the browser within two minutes.");
        UserGrant grant = await _signIn.AuthorizeAsync(CancellationToken.None);
        JiraSite site = grant.Sites.FirstOrDefault(site => site.Id == _file.CloudId)
            ?? throw new InvalidOperationException("The sign-in does not reach the site of the private file.");
        JiraCredentials credentials = await _signIn.OpenSiteAsync(grant, site, CancellationToken.None);
        Connections.Update(ConnectionId, settings => settings.WithCredentials(credentials));
        User = await Client.GetMyselfAsync(CancellationToken.None);
      }
      Connections.Update(ConnectionId, settings => settings with { Username = User.AccountId });
    }

    /// <summary>Checks that no line of the log holds a token of the run.</summary>
    public ValueTask DisposeAsync() {
      IEnumerable<string> lines = Enum.GetValues<LogLevel>().SelectMany(_log.GetLines);
      if (lines.Any(line => _secrets.Any(line.Contains))) {
        throw new InvalidOperationException("The log of the plugin holds a token.");
      }
      return ValueTask.CompletedTask;
    }

    /// <summary>Returns a day that no other test uses, and forgets the calls and the tag entries of the last test.</summary>
    public DateOnly StartOnNewDay() {
      Http.Clear();
      Timeline.Clear();
      _nextDay = _nextDay.AddDays(5);
      return _nextDay;
    }

    /// <summary>Creates a task and waits until the search of Jira finds it.</summary>
    public async Task<LiveTask> CreateTaskAsync(bool isAssignedToMe = false) {
      object assignee = isAssignedToMe ? new { User.AccountId } : null!;
      string answer = await SendAsync(HttpMethod.Post, "/rest/api/3/issue", new {
        Fields = new {
          Project = new { Key = _file.ProjectKey },
          Summary = "Live test of the plugin",
          Issuetype = new { Name = "Task" },
          Assignee = assignee,
        },
      });
      string key = JsonText.Read<CreatedTask>(answer).Key;
      _ownKeys.Add(key);
      var task = new LiveTask(this, key);
      try {
        await WaitUntilFoundAsync(PushQuery.FindTasks([key]), key);
        return task;
      } catch {
        await task.DisposeAsync();
        throw;
      }
    }

    /// <summary>Deletes a task when it still exists.</summary>
    public async Task DeleteTaskAsync(string key) {
      try {
        await SendAsync(HttpMethod.Delete, "/rest/api/3/issue/" + key, null);
      } catch (JiraApiException error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound) {
        // The test has deleted it.
      }
    }

    /// <summary>Returns the worklogs of a task on a day and on the days around it, by their start.</summary>
    public async Task<IReadOnlyList<JiraWorklog>> GetWorklogsAsync(LiveTask task, DateOnly day) {
      JiraWorklogPage page = await Client.GetWorklogsAsync(
          task.Key, ToTime(day, "0:00").AddDays(-1), ToTime(day, "0:00").AddDays(2), 0, CancellationToken.None);
      return [.. page.Worklogs.OrderBy(worklog => worklog.Started)];
    }

    /// <summary>Creates a worklog without the push.</summary>
    public Task AddWorklogAsync(LiveTask task, DateTimeOffset start, int minutes) {
      return Client.AddWorklogAsync(task.Key, start, minutes * 60, null, CancellationToken.None);
    }

    /// <summary>
    /// Pushes a day. Throws before the push when the user has a worklog on the day that no test has created, because the
    /// push would delete it.
    /// </summary>
    public async Task<PushReport> PushAsync(DateOnly day) {
      JiraIssuePage page = await Client.SearchIssuesAsync(
          PushQuery.FindWorklogs(day, day), null, CancellationToken.None);
      if (page.Issues.Any(issue => !_ownKeys.Contains(issue.Key))) {
        throw new InvalidOperationException($"The user has worklogs on {day:yyyy-MM-dd} that no test has created.");
      }
      return await _push.PushAsync(ConnectionId, day, day, CancellationToken.None);
    }

    /// <summary>Waits until a search finds a task.</summary>
    public Task WaitUntilFoundAsync(string query, string key) {
      return WaitForSearchAsync(query, page => page.Issues.Any(issue => issue.Key == key));
    }

    /// <summary>
    /// Waits until the first page of a search is as expected. The search of Jira follows a change after a few seconds.
    /// During that time its answers can go back and forth, so the expected answer has to last.
    /// </summary>
    public async Task WaitForSearchAsync(string query, Func<JiraIssuePage, bool> isExpected) {
      DateTime end = DateTime.UtcNow + _searchTimeout;
      DateTime? expectedSince = null;
      while (true) {
        JiraIssuePage page = await Client.SearchIssuesAsync(query, null, CancellationToken.None);
        expectedSince = isExpected(page) ? expectedSince ?? DateTime.UtcNow : null;
        if (DateTime.UtcNow - expectedSince >= _steadyTime) {
          return;
        }
        if (DateTime.UtcNow > end) {
          throw new TimeoutException("The search of Jira does not give the expected answer: " + query);
        }
        await Task.Delay(300);
      }
    }

    /// <summary>Adds a tag entry.</summary>
    public void Tag(DateOnly day, string start, string end, string? note, LiveTask task) {
      Timeline.Add(day.ToDateTime(TimeOnly.Parse(start)), day.ToDateTime(TimeOnly.Parse(end)), note, task.Tag);
    }

    /// <summary>Returns a time of day in the time zone of the Jira profile.</summary>
    public DateTimeOffset ToTime(DateOnly day, string time) {
      TimeZoneInfo zone = User.TimeZone == null
          ? TimeZoneInfo.Local
          : TimeZoneInfo.FindSystemTimeZoneById(User.TimeZone);
      var local = day.ToDateTime(TimeOnly.Parse(time));
      return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private JiraCredentials ReadCredentials() {
      return new JiraCredentials(
          _file.CloudId!,
          _file.SiteUrl,
          "",
          _file.AccessToken ?? "",
          string.IsNullOrEmpty(_file.RefreshToken) ? null : _file.RefreshToken,
          _file.ExpiresAt ?? default);
    }

    private void WriteTokens(JiraCredentials credentials) {
      foreach (string? secret in new[] { credentials.AccessToken, credentials.RefreshToken }) {
        if (!string.IsNullOrEmpty(secret)) {
          _secrets.Add(secret);
        }
      }
      LiveFile file = _file with {
        AccessToken = credentials.AccessToken,
        RefreshToken = credentials.RefreshToken,
        ExpiresAt = credentials.ExpiresAt,
      };
      file.Write();
    }

    private Task<string> SendAsync(HttpMethod method, string path, object? body) {
      return _requestSender.SendAsync(
          new StoredCredentials(Connections, ConnectionId), method, path, body, CancellationToken.None);
    }

    /// <summary>The answer to a created task.</summary>
    private sealed record CreatedTask(string Key);
  }
}
