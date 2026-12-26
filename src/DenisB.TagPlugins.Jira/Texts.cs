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
      ["ConnectTo"] = "Connect to:",
      ["JiraCloud"] = "Jira Cloud",
      ["JiraSite"] = "Jira site",
      ["SaveWork"] = "Save Work",
      ["TryConnectingAgain"] = "Try connecting again",
      ["UseThisSite"] = "Use this site",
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
