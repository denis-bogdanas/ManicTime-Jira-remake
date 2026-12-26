using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Offers the tasks of Jira as tags. ManicTime asks it for one instance per connection.</summary>
  [TagSourceSettings(typeof(JiraTagSourceSettings))]
  public class JiraTagSource : BasicTagSource {
    private readonly TaskImport _taskImport;
    private readonly ILogger<JiraTagSourceInstance> _instanceLogger;

    public JiraTagSource(
        ITagSourceCache tagSourceCache, TaskImport taskImport, ILogger<JiraTagSourceInstance> instanceLogger)
        : base(tagSourceCache) {
      _taskImport = taskImport;
      _instanceLogger = instanceLogger;
    }

    /// <inheritdoc />
    protected override BasicTagSourceInstance CreateServerTagSourceInstance(
        ITagSourceSettings settings, string cacheTimestamp) {
      return new JiraTagSourceInstance(_taskImport, _instanceLogger, (JiraTagSourceSettings)settings);
    }
  }
}
