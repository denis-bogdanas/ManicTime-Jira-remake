using System;
using System.Text.Json.Serialization;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>A worklog as Jira returns it.</summary>
  /// <param name="Id">The id.</param>
  /// <param name="Author">The user who owns the worklog.</param>
  /// <param name="Started">The start.</param>
  /// <param name="TimeSpentSeconds">The duration in seconds.</param>
  /// <param name="Comment">The comment, or null when the worklog has none.</param>
  public record JiraWorklog(
      string Id,
      JiraUser? Author,
      [property: JsonConverter(typeof(JiraTimeConverter))] DateTimeOffset Started,
      int TimeSpentSeconds,
      string? Comment);
}
