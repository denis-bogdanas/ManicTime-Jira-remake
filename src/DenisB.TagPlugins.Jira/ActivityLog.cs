using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;

namespace DenisB.TagPlugins.Jira {
  /// <summary>
  /// Writes to the log of ManicTime what the plugin does. Each new worklog has a line. The other lines form the detailed
  /// log, which the plugin writes only while the user has it switched on for at least one connection. No line holds a
  /// token.
  /// </summary>
  public partial class ActivityLog {
    private readonly JiraConnections _connections;
    private readonly IInformationLog _log;

    public ActivityLog(JiraConnections connections, IInformationLog log) {
      _connections = connections;
      _log = log;
    }

    /// <summary>Writes a worklog that the plugin is about to create, with or without the detailed log.</summary>
    public void WriteNewWorklog(string taskKey, object worklog) {
      _log.Write(
          "AddWorklog"
          + JsonText.Write(new { Issue = taskKey, Worklog = worklog, IsTempoEnabled = false, IsCloud = true }));
    }

    /// <summary>Writes the method and the URL of a request to the detailed log.</summary>
    public void WriteRequest(HttpRequestMessage request) {
      WriteDetail($"Request: {request.Method} {TokenPattern().Replace($"{request.RequestUri}", "$1(removed)")}");
    }

    /// <summary>Writes the JQL query of a search to the detailed log.</summary>
    public void WriteQuery(string query) => WriteDetail($"JQL: {query}");

    /// <summary>Writes what a push did with a piece of work or with a worklog to the detailed log.</summary>
    public void WriteDecision(PushRow row) {
      string text = $"Push: {row.Action} {row.TaskKey} {row.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
      WriteDetail(row.SkipReason is SkipReason reason ? $"{text} {reason}" : text);
    }

    /// <summary>Matches a parameter of a URL whose name says that it holds a token.</summary>
    [GeneratedRegex("([?&][^=&]*token[^=&]*=)[^&]*", RegexOptions.IgnoreCase)]
    private static partial Regex TokenPattern();

    private void WriteDetail(string text) {
      if (_connections.GetAll().Any(connection => connection.Settings.IsDetailedLogEnabled)) {
        _log.Write(text);
      }
    }
  }
}
