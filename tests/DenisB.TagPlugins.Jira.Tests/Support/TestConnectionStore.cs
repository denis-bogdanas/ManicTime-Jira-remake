using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>
  /// Holds connections in memory, each in the JSON form in which ManicTime stores it. A test therefore sees a field that
  /// gets lost on the way to the store.
  /// </summary>
  public class TestConnectionStore : IConnectionStore {
    private readonly Lock _lock = new();
    private readonly List<Record> _records = [];
    private int _lastId;

    /// <summary>
    /// Reports each save before it returns, on another thread and with the same settings object, as ManicTime does.
    /// </summary>
    public event Action<JiraConnection>? Saved;

    /// <summary>The number of calls of <see cref="Save"/>.</summary>
    public int SaveCount { get; private set; }

    /// <summary>Stores a new connection.</summary>
    public JiraConnection Add(string name, JiraTagSourceSettings settings, params string[] startingTags) {
      lock (_lock) {
        var connection = new JiraConnection(++_lastId, name, settings) { StartingTags = startingTags };
        _records.Add(Record.From(connection));
        return connection;
      }
    }

    /// <summary>Removes a connection.</summary>
    public void Remove(int id) {
      lock (_lock) {
        _records.RemoveAll(record => record.Id == id);
      }
    }

    /// <summary>Returns the settings of a connection as ManicTime stores them, by field name.</summary>
    public IDictionary<string, object?> GetStoredSettings(int id) {
      lock (_lock) {
        return _records.Single(record => record.Id == id).Settings;
      }
    }

    /// <inheritdoc />
    public IReadOnlyList<JiraConnection> GetConnections() {
      lock (_lock) {
        return [.. _records.Select(record => record.ToConnection())];
      }
    }

    /// <inheritdoc />
    public void Save(JiraConnection connection) {
      lock (_lock) {
        _records[_records.FindIndex(record => record.Id == connection.Id)] = Record.From(connection);
        SaveCount++;
      }
      Task.Run(() => Saved?.Invoke(connection)).Wait();
    }

    /// <summary>A connection in its stored form.</summary>
    private sealed record Record(int Id, string Name, IReadOnlyList<string> StartingTags, ExpandoObject Settings) {
      public static Record From(JiraConnection connection) {
        return new Record(
            connection.Id, connection.Name, connection.StartingTags, TagSourceInstanceDocument.CreateSettings(
              connection.Settings));
      }

      public JiraConnection ToConnection() {
        var document = new TagSourceInstanceDocument(Id, "", Name, [], false, Settings, default, "");
        return new JiraConnection(
            Id, Name, (JiraTagSourceSettings)document.GetSettings(typeof(JiraTagSourceSettings))) {
          StartingTags = StartingTags,
        };
      }
    }
  }
}
