using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Settings;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>Creates the clients for the REST API of Jira.</summary>
  public class JiraClientFactory {
    private readonly JiraRequestSender _requestSender;
    private readonly JiraConnections _connections;
    private readonly ActivityLog _activityLog;
    private readonly ILogger<JiraClient> _logger;

    public JiraClientFactory(
        JiraRequestSender requestSender,
        JiraConnections connections,
        ActivityLog activityLog,
        ILogger<JiraClient> logger) {
      _requestSender = requestSender;
      _connections = connections;
      _activityLog = activityLog;
      _logger = logger;
    }

    /// <summary>Returns a client that uses the credentials of a stored connection.</summary>
    public JiraClient Create(int connectionId) => Create(new StoredCredentials(_connections, connectionId));

    /// <summary>Returns a client that uses the credentials of <paramref name="credentials"/>.</summary>
    public JiraClient Create(ICredentialSource credentials) =>
        new(_requestSender, credentials, _activityLog, _logger);
  }
}
