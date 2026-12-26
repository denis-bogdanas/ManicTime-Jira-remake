using System;
using Finkit.ManicTime.Common;
using Finkit.ManicTime.Shared.AppSettings;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>A row of the result window.</summary>
  /// <param name="Number">The number of the row, from 1 on. It makes the automation ids of the links unique.</param>
  /// <param name="Row">The line of the report.</param>
  public record PushResultRow(int Number, PushRow Row) {
    /// <summary>The day.</summary>
    public string Day => Row.Day.ToDateTime(TimeOnly.MinValue).ToDateTimeString(DateTimeFormat.ShortDate);

    /// <summary>The key of the task.</summary>
    public string TaskKey => Row.TaskKey;

    /// <summary>The duration in hours.</summary>
    public string Duration => Row.Duration.ToTimeSpanString(TimeSpanFormat.Hours);

    /// <summary>The note.</summary>
    public string? Note => Row.Note;

    /// <summary>The name of the action.</summary>
    public string Action => Texts.Get(Row.Action.ToString());

    /// <summary>Whether the action is a link that shows its reason.</summary>
    public bool HasReason => Row.SkipReason != null;

    /// <summary>Whether the action is a plain text.</summary>
    public bool HasNoReason => !HasReason;

    /// <summary>Whether the action failed. The result is then a link that shows the error.</summary>
    public bool HasFailed => Row.Error != null;

    /// <summary>Whether the action succeeded.</summary>
    public bool HasSucceeded => !HasFailed;

    /// <summary>The result of the action.</summary>
    public string Result => Texts.Get(HasFailed ? "Error" : "Ok");

    /// <summary>The automation id of the link to the task.</summary>
    public string TaskLinkId => $"TaskLink{Number}";

    /// <summary>The automation id of the link to the reason.</summary>
    public string SkipLinkId => $"SkipLink{Number}";

    /// <summary>The automation id of the link to the error.</summary>
    public string ErrorLinkId => $"ErrorLink{Number}";

    /// <summary>Returns the text that a screen reader reads for the row.</summary>
    public override string ToString() {
      return $"{Day}, {TaskKey}, {Duration}, {Note}, {Action}, {Result}";
    }
  }
}
