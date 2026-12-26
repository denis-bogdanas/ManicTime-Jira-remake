using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>Writes each request to the detailed log and passes it on to another sender.</summary>
  public class LoggedHttpSender : IHttpSender {
    private readonly IHttpSender _sender;
    private readonly ActivityLog _activityLog;

    public LoggedHttpSender(IHttpSender sender, ActivityLog activityLog) {
      _sender = sender;
      _activityLog = activityLog;
    }

    /// <inheritdoc />
    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      _activityLog.WriteRequest(request);
      return _sender.SendAsync(request, cancellationToken);
    }
  }
}
