using System;
using System.Windows;
using Finkit.ManicTime.Client.Main.Views;
using Finkit.ManicTime.Client.Views.WindowFrame;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Reads the day from the main window of ManicTime.</summary>
  public class HostDayView : IDayView {
    private readonly ILogger<HostDayView> _logger;

    public HostDayView(ILogger<HostDayView> logger) {
      _logger = logger;
    }

    /// <inheritdoc />
    public DateOnly? GetDay() {
      try {
        var frame = (WindowFrameViewModel)Application.Current.MainWindow.Content;
        var main = (MainViewModel)frame.Content;
        return DateOnly.FromDateTime(main.DayMainViewModel.DayState.CurrentUnshiftedDateTime);
      } catch (Exception error) {
        // The main window belongs to ManicTime, and its structure can change with any version.
        _logger.LogWarning(error, "The day of the Day view cannot be read.");
        return null;
      }
    }
  }
}
