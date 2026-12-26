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

    /// <summary>The settings that <see cref="Update"/> is saving, or null.</summary>
    private volatile JiraTagSourceSettings? _saving;

    public JiraConnections(IConnectionStore store) {
      _store = store;
    }


    /// <summary>Returns all connections.</summary>
    public IReadOnlyList<JiraConnection> GetAll() => _store.GetConnections();

    /// <summary>Returns the connection with an id. Throws when it does not exist.</summary>
    public JiraConnection Get(int id) {
      return _store.GetConnections().FirstOrDefault(connection => connection.Id == id)
          ?? throw new InvalidOperationException($"The Jira connection {id} does not exist any more.");
    }

    /// <summary>
    /// Tells whether a save that ManicTime reports comes from <see cref="Update"/> and not from the user. ManicTime
    /// reports a save before it ends, on a thread of its own, and passes on the settings object of the save.
    /// </summary>
    public bool IsUpdating(object settings) => ReferenceEquals(settings, _saving);

    /// <summary>Applies a change to the stored settings of a connection and returns the settings after it.</summary>
    public JiraTagSourceSettings Update(int id, Func<JiraTagSourceSettings, JiraTagSourceSettings> change) {
      lock (_lock) {
        JiraConnection connection = Get(id);
        JiraTagSourceSettings settings = change(connection.Settings).ToStored();
        _saving = settings;
        try {
          _store.Save(connection with { Settings = settings });
        } finally {
          _saving = null;
        }
        return settings;
      }
    }
  }
}
