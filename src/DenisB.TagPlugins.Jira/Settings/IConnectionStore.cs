using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>The Jira connections of this plugin, as ManicTime stores them.</summary>
  public interface IConnectionStore {
    /// <summary>Returns the stored connections.</summary>
    IReadOnlyList<JiraConnection> GetConnections();

    /// <summary>Replaces the name and the settings of the stored connection with the same id.</summary>
    void Save(JiraConnection connection);
  }
}
