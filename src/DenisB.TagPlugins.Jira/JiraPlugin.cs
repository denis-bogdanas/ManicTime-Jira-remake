using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Shared.Plugins;
using Finkit.ManicTime.Shared.Plugins.ServiceProviders.Manager;
using Finkit.ManicTime.Shared.Plugins.ServiceProviders.PluginCommands;

namespace DenisB.TagPlugins.Jira {
  /// <summary>The entry point of the plugin. ManicTime creates it once after it has loaded the assembly.</summary>
  [Plugin]
  public class JiraPlugin {
    /// <summary>The id of the plugin, under which ManicTime also stores its connections.</summary>
    public const string Id = "DenisB.TagSource.Jira";

    public JiraPlugin(IPluginCommandRegistry commandRegistry, PluginContext context) {
      Texts.Register();
      commandRegistry.RegisterCommand<SaveWorkCommand>(context.Spec);
      commandRegistry.RegisterCommand<SettingsCommand>(context.Spec);
    }
  }
}
