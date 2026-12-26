using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>
  /// Reads and changes the stored connections. An import, a push and a token refresh can change the same connection at
  /// the same time, so each change starts from the settings that are stored at that moment.
  /// </summary>
  public class JiraConnections {
    private readonly IConnectionStore _store;
    private readonly Lock _lock = new();

    public JiraConnections(IConnectionStore store) {
      _store = store;
    }

    /// <summary>Whether the current thread is saving a change of the plugin.</summary>
    public bool IsUpdating => _lock.IsHeldByCurrentThread;

    /// <summary>Returns all connections.</summary>
    public IReadOnlyList<JiraConnection> GetAll() => _store.GetConnections();

    /// <summary>Returns the connection with an id. Throws when it does not exist.</summary>
    public JiraConnection Get(int id) {
      return _store.GetConnections().FirstOrDefault(connection => connection.Id == id)
          ?? throw new InvalidOperationException($"The Jira connection {id} does not exist any more.");
    }

    /// <summary>Applies a change to the stored settings of a connection and returns the settings after it.</summary>
    public JiraTagSourceSettings Update(int id, Func<JiraTagSourceSettings, JiraTagSourceSettings> change) {
      lock (_lock) {
        JiraConnection connection = Get(id);
        JiraTagSourceSettings settings = change(connection.Settings).ToStored();
        _store.Save(connection with { Settings = settings });
        return settings;
      }
    }
  }
}
