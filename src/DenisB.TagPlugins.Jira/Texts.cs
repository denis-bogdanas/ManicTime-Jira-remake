using System.Collections.Generic;
using Finkit.ManicTime.Common.Localization;

namespace DenisB.TagPlugins.Jira {
  /// <summary>
  /// The interface texts of the plugin. <see cref="Register"/> adds them to the English texts of ManicTime, where the
  /// views find them under the key <c>DenisB.TagSource.Jira.&lt;name&gt;</c>.
  /// </summary>
  public static class Texts {
    private const string _keyPrefix = JiraPlugin.Id + ".";

    private static readonly Dictionary<string, string> _english = new() {
      ["Add"] = "Add",
      ["AllSaved"] = "All Jira Tags saved successfully.",
      ["AlreadySaved"] = "Already saved.",
      ["AssignedToMe"] = "Assigned to me",
      ["BrowseProjectsPermissionRequired"] = "You need the permission \"Browse Projects\" to use this project.",
      ["CapWarning"] = "The import loads only the first {0:N0} tasks.",
      ["ConnectTo"] = "Connect to:",
      ["Day"] = "Day",
      ["Delete"] = "Delete",
      ["Error"] = "Error",
      ["FailedToSave"] = "{0} of {1} Jira Tags failed to save.",
      ["JiraCloud"] = "Jira Cloud",
      ["JiraConnection"] = "Jira connection",
      ["JiraSite"] = "Jira site",
      ["LastSaveOn"] = "Last save on",
      ["MaxRangeExceeded"] = "Maximum sync range is {0} days",
      ["Never"] = "Never",
      ["NoAnswer"] = "Jira gave no answer.",
      ["NothingToSave"] = "No Jira Tags were found.",
      ["NumberOfTasksFound"] = "No. of tasks found",
      ["Ok"] = "OK",
      ["Projects"] = "Projects",
      ["PushCanceled"] = "The push was canceled. The rows show what it did before.",
      ["RequestRefused"] = "Jira refused the request.",
      ["SaveTagsAsWork"] = "Save Tags as Work in Jira",
      ["SaveWork"] = "Save Work",
      ["SelectAll"] = "Select all",
      ["SelectionCount"] = "({0}/{1} selected)",
      ["ShowTasks"] = "Show tasks",
      ["SeveralTasks"] = "The tag names more than one task. Leave only one of them in the tag, and save again. The "
          + "worklogs that the tasks have in Jira stay as they are.",
      ["Skip"] = "Skip",
      ["SignInRequired"] = "The connection to Jira needs a new sign-in. Open the settings of the connection and "
          + "connect again.",
      ["Task"] = "Task",
      ["TaskNotReturned"] = "Jira did not return the task. Either it does not exist, or you may not see it or log work "
          + "on it. The worklogs that it has in Jira stay as they are.",
      ["TaskStatuses"] = "Task statuses",
      ["TryConnectingAgain"] = "Try connecting again",
      ["UseThisSite"] = "Use this site",
      ["WriteDetailedLog"] = "Write a detailed log",
    };

    /// <summary>Adds the texts to the texts of ManicTime.</summary>
    public static void Register() {
      foreach ((string name, string text) in _english) {
        Translation.Default[_keyPrefix + name] = text;
      }
    }

    /// <summary>Returns the text with a name of this class.</summary>
    public static string Get(string name) => _english[name];
  }
}
