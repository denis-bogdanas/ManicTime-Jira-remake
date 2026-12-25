using System.Threading.Tasks;
using Finkit.ManicTime.Common.TagSources;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>The part of ManicTime's tag source settings window that belongs to this plugin.</summary>
  public class JiraSettingsViewModel : TagSourceSettingsViewModel {
    /// <inheritdoc />
    public override bool ShowStartingTags => true;

    /// <inheritdoc />
    public override void Initialize(ITagSourceSettings? settings) {
      Settings = settings ?? new JiraTagSourceSettings();
    }

    /// <inheritdoc />
    public override Task<bool> BeforeOk() => Task.FromResult(true);

    /// <inheritdoc />
    public override Task OnOk() => Task.CompletedTask;

    /// <inheritdoc />
    public override void OnCancelLongRunningTask() {
    }
  }
}
