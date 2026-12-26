using System;
using System.Windows;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>
  /// Opens the windows that follow a push. Each one covers the window that owns it, and a call returns when the user has
  /// closed it.
  /// </summary>
  public interface ISaveWorkDialogs {
    /// <summary>Shows what a push did.</summary>
    /// <param name="owner">The window that owns the new one.</param>
    /// <param name="report">The report of the push.</param>
    /// <param name="siteUrl">The URL of the Jira site, or null when it is not known.</param>
    void ShowResult(Window? owner, PushReport report, string? siteUrl);

    /// <summary>Shows a text.</summary>
    void ShowInformation(Window? owner, string text);

    /// <summary>Shows an error.</summary>
    void ShowError(Window? owner, Exception error);
  }
}
