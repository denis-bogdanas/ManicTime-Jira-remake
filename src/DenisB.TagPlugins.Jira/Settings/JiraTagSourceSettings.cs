using System;
using System.Collections.Generic;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.SaveWork;
using Finkit.ManicTime.Common.TagSources;
using Finkit.ManicTime.Shared.TimeSheet;
using Newtonsoft.Json;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>
  /// The settings that ManicTime stores with a Jira connection, as JSON with the names of the properties. A new object
  /// holds the settings of a new connection. The dates are in UTC.
  /// </summary>
  public record JiraTagSourceSettings : ITagSourceSettings {
    /// <summary>The URL of the Jira site.</summary>
    public string? Url { get; init; }

    /// <summary>The Atlassian account id for Jira Cloud, or the user name for Jira Server.</summary>
    public string? Username { get; init; }

    /// <summary>The password for Jira Server, encrypted with the protection service of ManicTime.</summary>
    public string? Password { get; init; }

    /// <summary>The token of the Tempo REST API.</summary>
    public string? TempoToken { get; init; }

    /// <summary>Whether a push goes to Tempo.</summary>
    public bool IsTempoEnabled { get; init; }

    /// <summary>The projects whose tasks the plugin imports. An empty list stands for all projects.</summary>
    public IReadOnlyList<ProjectItem>? ProjectModelItems { get; init; }

    /// <summary>The statuses of the tasks that the plugin imports. An empty list stands for all.</summary>
    public IReadOnlyList<IssueStatusItem>? IssueStatusesModelItems { get; init; }

    /// <summary>Whether the plugin imports all tasks or only those of the user.</summary>
    public IssuesAssignedOption IssuesAssignedOption { get; init; }

    /// <summary>Whether the plugin writes its requests and its decisions to the log of ManicTime.</summary>
    public bool IsDetailedLogEnabled { get; init; }

    /// <summary>The first day of the last push, or null when there was none.</summary>
    public DateTime? LastWorkUpdateFrom { get; init; }

    /// <summary>The last day of the last push, or null when there was none.</summary>
    public DateTime? LastWorkUpdateTo { get; init; }

    /// <summary>Whether a push rounds the durations.</summary>
    public bool EnableRounding { get; init; }

    /// <summary>Whether rounding turns a duration of zero into one step of the precision.</summary>
    public bool NeverRoundToZero { get; init; }

    /// <summary>The precision of the rounding.</summary>
    public int RoundingPrecisionInMinutes { get; init; }

    /// <summary>The direction of the rounding.</summary>
    public RoundingOption RoundingOption { get; init; }

    /// <summary>How a push groups tag entries into worklogs.</summary>
    public GroupByOption GroupByOption { get; init; }

    /// <summary>The access token of Jira Cloud.</summary>
    public string? AccessToken { get; init; }

    /// <summary>The refresh token of Jira Cloud.</summary>
    public string? RefreshToken { get; init; }

    /// <summary>The id of the Jira Cloud site. It is set for a connection to Jira Cloud and for no other.</summary>
    public string? CloudId { get; init; }

    /// <summary>The time at which the access token expires.</summary>
    public DateTime ExpiresAt { get; init; }

    /// <summary>Whether the connection leads to Jira Cloud.</summary>
    [JsonIgnore]
    public bool IsCloud => CloudId != null;

    /// <summary>Returns the credentials of a connection to Jira Cloud.</summary>
    public JiraCredentials GetCredentials() {
      return new JiraCredentials(CloudId ?? "", Url, Username ?? "", AccessToken ?? "", RefreshToken, ExpiresAt);
    }

    /// <summary>Returns the settings with other credentials.</summary>
    public JiraTagSourceSettings WithCredentials(JiraCredentials credentials) {
      return this with {
        CloudId = credentials.CloudId,
        Url = credentials.SiteUrl,
        Username = credentials.AccountId,
        AccessToken = credentials.AccessToken,
        RefreshToken = credentials.RefreshToken,
        ExpiresAt = credentials.ExpiresAt,
      };
    }

    /// <summary>Returns the settings as the plugin stores them: a Cloud connection keeps no password.</summary>
    public JiraTagSourceSettings ToStored() {
      return IsCloud ? this with { Password = null } : this;
    }

    /// <summary>Returns a text without the settings, because they hold tokens.</summary>
    public override sealed string ToString() => nameof(JiraTagSourceSettings);
  }
}
