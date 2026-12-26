using DenisB.TagPlugins.Jira.Settings;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>The credentials that ManicTime stores with a connection.</summary>
  public class StoredCredentials : ICredentialSource {
    private readonly JiraConnections _connections;
    private readonly int _connectionId;

    public StoredCredentials(JiraConnections connections, int connectionId) {
      _connections = connections;
      _connectionId = connectionId;
    }

    /// <inheritdoc />
    public JiraCredentials Get() => _connections.Get(_connectionId).Settings.GetCredentials();

    /// <inheritdoc />
    public JiraCredentials Replace(JiraCredentials old, JiraCredentials credentials) {
      return _connections.Update(
          _connectionId,
          settings => settings.AccessToken == old.AccessToken ? settings.WithCredentials(credentials) : settings)
          .GetCredentials();
    }
  }
}
