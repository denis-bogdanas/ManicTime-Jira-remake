using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Offers the tasks of Jira as tags. ManicTime asks it for one instance per connection.</summary>
  [TagSourceSettings(typeof(JiraTagSourceSettings))]
  public class JiraTagSource : BasicTagSource {
    public JiraTagSource(ITagSourceCache tagSourceCache)
        : base(tagSourceCache) {
    }

    /// <inheritdoc />
    protected override BasicTagSourceInstance CreateServerTagSourceInstance(
        ITagSourceSettings settings, string cacheTimestamp) {
      return new JiraTagSourceInstance((JiraTagSourceSettings)settings);
    }
  }
}
