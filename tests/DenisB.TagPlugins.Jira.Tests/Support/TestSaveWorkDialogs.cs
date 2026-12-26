using System;
using System.Collections.Generic;
using System.Windows;
using DenisB.TagPlugins.Jira.SaveWork;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Records the windows that follow a push.</summary>
  public class TestSaveWorkDialogs : ISaveWorkDialogs {
    /// <summary>The errors that the plugin showed.</summary>
    public IList<Exception> Errors { get; } = [];

    /// <summary>The reports that the plugin showed.</summary>
    public IList<PushReport> Reports { get; } = [];

    /// <summary>The texts that the plugin showed.</summary>
    public IList<string> Texts { get; } = [];

    /// <inheritdoc />
    public void ShowResult(Window? owner, PushReport report, string? siteUrl) => Reports.Add(report);

    /// <inheritdoc />
    public void ShowInformation(Window? owner, string text) => Texts.Add(text);

    /// <inheritdoc />
    public void ShowError(Window? owner, Exception error) => Errors.Add(error);
  }
}
