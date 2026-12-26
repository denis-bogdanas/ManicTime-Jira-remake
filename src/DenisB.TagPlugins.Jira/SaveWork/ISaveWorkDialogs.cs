using System;
using System.Windows;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Opens the windows that follow a push.</summary>
  public interface ISaveWorkDialogs {
    /// <summary>Shows an error and waits until the user closes the window.</summary>
    /// <param name="owner">The window that the new one covers.</param>
    /// <param name="error">The error.</param>
    void ShowError(Window? owner, Exception error);
  }
}
