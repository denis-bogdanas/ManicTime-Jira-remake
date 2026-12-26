using System.Collections.Generic;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira {
  /// <summary>
  /// Offers the tasks of Jira as tags. ManicTime asks it for one instance per connection, and it reports each save of a
  /// connection. A save by the user starts an import. A save by the plugin, such as of a new token or of the last pushed
  /// days, starts none, because it changes nothing about the tasks.
  /// </summary>
  [TagSourceSettings(typeof(JiraTagSourceSettings))]
  public class JiraTagSource : BasicTagSource, ITagSource {
    private readonly JiraConnections _connections;
    private readonly TaskImport _taskImport;
    private readonly ILogger<JiraTagSourceInstance> _instanceLogger;
    private readonly List<JiraTagSourceInstance> _instances = [];

    public JiraTagSource(
        ITagSourceCache tagSourceCache,
        JiraConnections connections,
        TaskImport taskImport,
        ILogger<JiraTagSourceInstance> instanceLogger)
        : base(tagSourceCache) {
      _connections = connections;
      _taskImport = taskImport;
      _instanceLogger = instanceLogger;
    }

    /// <inheritdoc />
    void ITagSource.InstanceUpdated(int instanceId, ITagSourceSettings settings) {
      if (!_connections.IsUpdating(settings)) {
        InstanceUpdated(instanceId, settings);
        return;
      }
      lock (_instances) {
        _instances.Find(instance => instance.InstanceId == instanceId)?.UpdateSettings(settings);
      }
    }

    /// <inheritdoc />
    void ITagSource.InstanceRemoved(int instanceId) {
      lock (_instances) {
        _instances.RemoveAll(instance => instance.InstanceId == instanceId);
      }
      InstanceRemoved(instanceId);
    }

    /// <inheritdoc />
    protected override BasicTagSourceInstance CreateServerTagSourceInstance(
        ITagSourceSettings settings, string cacheTimestamp) {
      var instance = new JiraTagSourceInstance(_taskImport, _instanceLogger, (JiraTagSourceSettings)settings);
      lock (_instances) {
        _instances.Add(instance);
      }
      return instance;
    }
  }
}
