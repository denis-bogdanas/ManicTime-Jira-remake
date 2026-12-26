using System;
using System.Windows;
using Finkit.ManicTime.Client.Main.Views;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Opens the windows through ManicTime.</summary>
  public class HostSaveWorkDialogs : ISaveWorkDialogs {
    /// <inheritdoc />
    public void ShowError(Window? owner, Exception error) => ViewHelper.ShowError(owner, error);
  }
}
