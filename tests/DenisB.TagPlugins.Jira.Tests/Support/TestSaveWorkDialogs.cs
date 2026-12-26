using System;
using System.Collections.Generic;
using System.Windows;
using DenisB.TagPlugins.Jira.SaveWork;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Records the windows that follow a push.</summary>
  public class TestSaveWorkDialogs : ISaveWorkDialogs {
    /// <summary>The errors that the plugin showed.</summary>
    public IList<Exception> Errors { get; } = [];

    /// <inheritdoc />
    public void ShowError(Window? owner, Exception error) => Errors.Add(error);
  }
}
