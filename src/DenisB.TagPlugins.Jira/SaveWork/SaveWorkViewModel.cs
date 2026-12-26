using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Client.Main.Views;
using Finkit.ManicTime.Common;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>The dialog that saves the tag entries of a range of days as work in Jira.</summary>
  public class SaveWorkViewModel : ViewModel {
    private const int _maxDays = 100;

    private readonly JiraConnections _connections;
    private readonly WorkPush _push;
    private readonly ISaveWorkDialogs _dialogs;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SaveWorkViewModel> _logger;

    /// <summary>Stops the running push. It is null when none runs.</summary>
    private CancellationTokenSource? _cancel;

    private JiraConnection? _selectedConnection;
    private DateTime _from;
    private DateTime _to;
    private string? _rangeWarning;
    private bool _showNothingToSave;
    private string _lastSave = "";

    public SaveWorkViewModel(
        JiraConnections connections,
        WorkPush push,
        IDayView dayView,
        ISaveWorkDialogs dialogs,
        TimeProvider timeProvider,
        ILogger<SaveWorkViewModel> logger) {
      _connections = connections;
      _push = push;
      _dialogs = dialogs;
      _timeProvider = timeProvider;
      _logger = logger;

      Name = Texts.Get("SaveTagsAsWork");
      Connections = connections.GetAll();
      SaveCommand = new DelegateCommand(() => _ = SaveAsync());
      SelectedConnection = Connections.FirstOrDefault();
      DateOnly day = dayView.GetDay() ?? DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
      _from = _to = day.ToDateTime(TimeOnly.MinValue);
    }

    /// <summary>The Jira connections.</summary>
    public IReadOnlyList<JiraConnection> Connections { get; }

    /// <summary>Whether the user can choose a connection.</summary>
    public bool ShowConnections => Connections.Count > 1;

    /// <summary>Saves the work.</summary>
    public DelegateCommand SaveCommand { get; }

    /// <summary>The connection to save to.</summary>
    public JiraConnection? SelectedConnection {
      get => _selectedConnection;
      set {
        _selectedConnection = value;
        OnPropertyChanged(nameof(SelectedConnection));
        SaveCommand.CanExecute = value != null;
        UpdateLastSave();
      }
    }

    /// <summary>The first day. A day after <see cref="To"/> takes that day along.</summary>
    public DateTime From {
      get => _from;
      set {
        _from = value.Date;
        OnPropertyChanged(nameof(From));
        if (_to < _from) {
          To = _from;
        }
      }
    }

    /// <summary>The last day. A day before <see cref="From"/> takes that day along.</summary>
    public DateTime To {
      get => _to;
      set {
        _to = value.Date;
        OnPropertyChanged(nameof(To));
        if (_from > _to) {
          From = _to;
        }
      }
    }

    /// <summary>The reason why the range is refused, or null.</summary>
    public string? RangeWarning {
      get => _rangeWarning;
      private set {
        _rangeWarning = value;
        OnPropertyChanged(nameof(RangeWarning));
        OnPropertyChanged(nameof(ShowRangeWarning));
      }
    }

    /// <summary>Whether the range is refused.</summary>
    public bool ShowRangeWarning => RangeWarning != null;

    /// <summary>Whether the last push found no Jira tag.</summary>
    public bool ShowNothingToSave {
      get => _showNothingToSave;
      private set {
        _showNothingToSave = value;
        OnPropertyChanged(nameof(ShowNothingToSave));
      }
    }

    /// <summary>The days of the last push to the connection.</summary>
    public string LastSave {
      get => _lastSave;
      private set {
        _lastSave = value;
        OnPropertyChanged(nameof(LastSave));
      }
    }

    /// <summary>
    /// Stops the running push. The dialog stays open until the push has ended. Returns false when no push runs.
    /// </summary>
    public bool CancelPush() {
      _cancel?.Cancel();
      return _cancel != null;
    }

    /// <summary>Checks the range and pushes it.</summary>
    public async Task SaveAsync() {
      if (SelectedConnection == null || IsBusy) {
        return;
      }
      int days = (To - From).Days + 1;
      RangeWarning = days > _maxDays
          ? string.Format(CultureInfo.CurrentCulture, Texts.Get("MaxRangeExceeded"), _maxDays)
          : null;
      if (ShowRangeWarning) {
        return;
      }
      int connectionId = SelectedConnection.Id;
      var from = DateOnly.FromDateTime(From);
      var to = DateOnly.FromDateTime(To);
      ShowNothingToSave = false;
      SaveCommand.CanExecute = false;
      IsBusy = true;
      using var cancel = new CancellationTokenSource();
      _cancel = cancel;
      PushReport? report = null;
      Exception? failure = null;
      try {
        report = await Task.Run(() => _push.PushAsync(connectionId, from, to, cancel.Token));
        ShowNothingToSave = !report.HasTaskEntries;
        if (report.FindLastSavedDay(from, to) is DateOnly last) {
          await Task.Run(() => StoreLastSave(connectionId, from, last));
          UpdateLastSave();
        }
      } catch (OperationCanceledException) when (cancel.IsCancellationRequested) {
        // The push had changed nothing yet.
      } catch (Exception error) {
        if (error is not SignInRequiredException) {
          _logger.LogError(error, "The push failed.");
        }
        failure = error;
      }
      _cancel = null;
      IsBusy = false;
      SaveCommand.CanExecute = true;
      if (failure != null) {
        _dialogs.ShowError(WindowHost, failure);
      } else if (report?.Rows.Count > 0) {
        _dialogs.ShowResult(WindowHost, report, _connections.Get(connectionId).Settings.Url);
      }
    }

    /// <summary>
    /// Handles the Cancel button, Esc and the close button of the title bar. Each of them stops a running push, and
    /// closes the dialog when none runs.
    /// </summary>
    protected override void OnWindowHostClosing(ref bool cancel) {
      if (CancelPush()) {
        cancel = true;
        return;
      }
      base.OnWindowHostClosing(ref cancel);
    }

    private void StoreLastSave(int connectionId, DateOnly from, DateOnly to) {
      _connections.Update(connectionId, settings => settings with {
        LastWorkUpdateFrom = ToUtc(from),
        LastWorkUpdateTo = ToUtc(to),
      });
    }

    private void UpdateLastSave() {
      if (SelectedConnection == null) {
        return;
      }
      JiraTagSourceSettings settings = _connections.Get(SelectedConnection.Id).Settings;
      if (settings.LastWorkUpdateFrom is not DateTime from || settings.LastWorkUpdateTo is not DateTime to) {
        LastSave = Texts.Get("Never");
        return;
      }
      string first = FormatDay(from);
      string last = FormatDay(to);
      LastSave = first == last ? first : $"{first} - {last}";
    }

    private DateTime ToUtc(DateOnly day) {
      return TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), _timeProvider.LocalTimeZone);
    }

    private string FormatDay(DateTime utc) {
      DateTime day = TimeZoneInfo.ConvertTimeFromUtc(
          DateTime.SpecifyKind(utc, DateTimeKind.Utc), _timeProvider.LocalTimeZone);
      return day.ToDateTimeString(DateTimeFormat.LongDate);
    }
  }
}
