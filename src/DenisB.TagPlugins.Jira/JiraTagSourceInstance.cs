using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;

namespace DenisB.TagPlugins.Jira {
  /// <summary>
  /// Imports the tasks of one connection as tags. ManicTime calls <see cref="Update"/> every ten minutes, after a save of
  /// the settings and when the user refreshes the tags.
  /// </summary>
  public class JiraTagSourceInstance : BasicTagSourceInstance {
    private volatile JiraTagSourceSettings _settings;

    public JiraTagSourceInstance(JiraTagSourceSettings settings) {
      _settings = settings;
    }

    /// <inheritdoc />
    public override void UpdateSettings(ITagSourceSettings settings) {
      _settings = (JiraTagSourceSettings)settings;
    }

    /// <inheritdoc />
    protected override void Update() {
      TagSourceCache.Update(InstanceId, [], null, persist: true, defaultIsAllowed: false);
    }
  }
}
