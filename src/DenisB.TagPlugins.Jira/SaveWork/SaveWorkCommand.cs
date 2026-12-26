using System;
using System.Windows;
using System.Windows.Threading;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Client.Main.Views;
using Finkit.ManicTime.Common;
using Finkit.ManicTime.Common.TagSources;
using Finkit.ManicTime.Shared.Plugins.ServiceProviders.PluginCommands;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>The menu entry "Save Work". It is enabled while at least one Jira connection exists.</summary>
  public class SaveWorkCommand : PluginCommand {
    private readonly IConnectionStore _connectionStore;
    private readonly Func<SaveWorkViewModel> _createViewModel;

    public SaveWorkCommand(
        IEventHub eventHub, IConnectionStore connectionStore, Func<SaveWorkViewModel> createViewModel) {
      _connectionStore = connectionStore;
      _createViewModel = createViewModel;
      eventHub.Subscribe<TagSourceCacheUpdatedEvent>(_ => UpdateCanExecute());
      UpdateCanExecute();
    }

    /// <inheritdoc />
    public override string Name => Texts.Get("SaveWork");

    /// <inheritdoc />
    public override void Execute() {
      using SaveWorkViewModel viewModel = _createViewModel();
      ViewHelper.ShowViewModelWindow(Application.Current.MainWindow, viewModel);
    }

    private static void RunOnUiThread(Action action) {
      Dispatcher? dispatcher = Application.Current?.Dispatcher;
      if (dispatcher == null || dispatcher.CheckAccess()) {
        action();
      } else {
        dispatcher.Invoke(action);
      }
    }

    private void UpdateCanExecute() {
      bool hasConnection = _connectionStore.GetConnections().Count > 0;
      RunOnUiThread(() => CanExecute = hasConnection);
    }
  }
}
