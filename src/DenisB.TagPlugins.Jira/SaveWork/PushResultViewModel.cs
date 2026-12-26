using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DenisB.TagPlugins.Jira.OAuth;
using Finkit.ManicTime.Client.Main.Views;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>The window that lists what a push did.</summary>
  public class PushResultViewModel : ViewModel {
    /// <param name="report">The report of the push.</param>
    /// <param name="siteUrl">The URL of the Jira site, or null when it is not known.</param>
    /// <param name="browser">Opens the tasks.</param>
    /// <param name="dialogs">Opens the reasons and the errors.</param>
    public PushResultViewModel(PushReport report, string? siteUrl, IBrowser browser, ISaveWorkDialogs dialogs) {
      Name = Texts.Get("SaveTagsAsWork");
      Rows = [.. report.Rows.Select((row, index) => new PushResultRow(index + 1, row))];
      int failures = report.Rows.Count(row => row.Error != null);
      HasFailures = failures > 0;
      Summary = HasFailures
          ? string.Format(CultureInfo.CurrentCulture, Texts.Get("FailedToSave"), failures, Rows.Count)
          : Texts.Get(report.FirstUnfinishedDay == null ? "AllSaved" : "PushCanceled");
      if (HasFailures && report.FirstUnfinishedDay != null) {
        Summary = $"{Texts.Get("PushCanceled")} {Summary}";
      }
      OpenTaskCommand = CreateCommand(row => {
        if (string.IsNullOrEmpty(siteUrl)) {
          return;
        }
        foreach (string key in row.TaskKey.Split(", ")) {
          browser.Open($"{siteUrl.TrimEnd('/')}/browse/{key}");
        }
      });
      ShowReasonCommand = CreateCommand(row => dialogs.ShowInformation(WindowHost, Texts.Get($"{row.SkipReason}")));
      ShowErrorCommand = CreateCommand(row => dialogs.ShowError(WindowHost, row.Error!));
    }

    /// <summary>The rows, in the order in which the push processed the work.</summary>
    public IReadOnlyList<PushResultRow> Rows { get; }

    /// <summary>Whether a row failed.</summary>
    public bool HasFailures { get; }

    /// <summary>The text below the rows.</summary>
    public string Summary { get; }

    /// <summary>Opens the task of a row in the browser.</summary>
    public DelegateCommand OpenTaskCommand { get; }

    /// <summary>Shows why the push skipped the work of a row.</summary>
    public DelegateCommand ShowReasonCommand { get; }

    /// <summary>Shows the error of a row.</summary>
    public DelegateCommand ShowErrorCommand { get; }

    /// <summary>Returns a command whose parameter is a row of the window.</summary>
    private static DelegateCommand CreateCommand(Action<PushRow> action) {
      return new DelegateCommand((object row) => action(((PushResultRow)row).Row)) { CanExecute = true };
    }
  }
}
