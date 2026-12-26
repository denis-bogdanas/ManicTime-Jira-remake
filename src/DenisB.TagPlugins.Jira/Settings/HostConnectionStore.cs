using System;
using System.Collections.Generic;
using System.Linq;
using Finkit.ManicTime.Common.TagSources;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>Reads and saves the connections of this plugin through ManicTime's list of tag sources.</summary>
  public class HostConnectionStore : IConnectionStore {
    private readonly TagSourceService _tagSourceService;

    public HostConnectionStore(TagSourceService tagSourceService) {
      _tagSourceService = tagSourceService;
    }

    /// <inheritdoc />
    public IReadOnlyList<JiraConnection> GetConnections() {
      return [
        .. GetInstances().Select(instance => new JiraConnection(
            instance.Id, instance.Name, instance.Settings as JiraTagSourceSettings ?? new JiraTagSourceSettings()) {
          StartingTags = instance.StartingTags,
        }),
      ];
    }

    /// <inheritdoc />
    public void Save(JiraConnection connection) {
      TagSourceInstance instance = GetInstances().FirstOrDefault(instance => instance.Id == connection.Id)
          ?? throw new InvalidOperationException($"The Jira connection {connection.Id} does not exist any more.");
      _tagSourceService.SaveTagSourceInstance(
          instance.CreateUpdated(connection.Name, instance.StartingTags, false, connection.Settings));
    }

    private IEnumerable<TagSourceInstance> GetInstances() {
      return _tagSourceService.GetTagSourceInstances()
          .Where(instance => instance.TagSource?.ServiceInfo.Id == JiraPlugin.Id);
    }
  }
}
