using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.OAuth;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>The Jira REST calls of the plugin, for one connection.</summary>
  public class JiraClient {
    private readonly JiraRequestSender _sender;
    private readonly ICredentialSource _credentials;

    public JiraClient(JiraRequestSender sender, ICredentialSource credentials) {
      _sender = sender;
      _credentials = credentials;
    }

    /// <summary>Returns the user of the connection.</summary>
    public Task<JiraUser> GetMyselfAsync(CancellationToken cancellationToken) {
      return GetAsync<JiraUser>("/rest/api/2/myself", cancellationToken);
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken) {
      string answer = await _sender.SendAsync(_credentials, HttpMethod.Get, path, body: null, cancellationToken)
          .ConfigureAwait(false);
      return JsonText.Read<T>(answer);
    }
  }
}
