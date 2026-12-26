using System;
using System.Windows;
using DenisB.TagPlugins.Jira.OAuth;
using Finkit.ManicTime.Client.Main.Views;
using Finkit.ManicTime.Common.Localization;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Opens the windows through ManicTime.</summary>
  public class HostSaveWorkDialogs : ISaveWorkDialogs {
    private readonly IBrowser _browser;

    public HostSaveWorkDialogs(IBrowser browser) {
      _browser = browser;
    }

    /// <inheritdoc />
    public void ShowResult(Window? owner, PushReport report, string? siteUrl) {
      using var viewModel = new PushResultViewModel(report, siteUrl, _browser, this);
      ViewHelper.ShowViewModelWindow(owner, viewModel);
    }

    /// <inheritdoc />
    public void ShowInformation(Window? owner, string text) {
      ViewHelper.ShowMessage(owner, Translation.Current["Information"], text, MessageButtons.Ok);
    }

    /// <inheritdoc />
    public void ShowError(Window? owner, Exception error) {
      using var viewModel = new PushErrorViewModel(error);
      ViewHelper.ShowViewModelWindow(owner, viewModel);
    }
  }
}
