using System;
using System.Windows;
using Finkit.ManicTime.Client.Main.Views;
using Finkit.ManicTime.Client.Plugins.Tags.TagEditor;
using Finkit.ManicTime.Common.Localization;
using Finkit.ManicTime.Shared.Plugins.ServiceProviders.PluginCommands;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>The menu entry "Settings", which opens ManicTime's tag source settings window for this plugin.</summary>
  public class SettingsCommand : PluginCommand {
    private readonly Func<AddTagProviderContainerViewModel> _createViewModel;

    public SettingsCommand(Func<AddTagProviderContainerViewModel> createViewModel) {
      _createViewModel = createViewModel;
      CanExecute = true;
      IconResource = "SettingsGeometry";
    }

    /// <inheritdoc />
    public override string Name => Translation.Current["Settings"];

    /// <inheritdoc />
    public override void Execute() {
      using AddTagProviderContainerViewModel viewModel = _createViewModel();
      viewModel.Initialize(JiraPlugin.Id);
      ViewHelper.ShowViewModelWindow(Application.Current.MainWindow, viewModel);
    }
  }
}
