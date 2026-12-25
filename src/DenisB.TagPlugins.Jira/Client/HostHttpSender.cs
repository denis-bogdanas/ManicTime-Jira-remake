using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Finkit.ManicTime.Shared.Http.HttpRequestSending;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>Sends requests through the HTTP sender of ManicTime, which follows the proxy settings of Windows.</summary>
  public class HostHttpSender : IHttpSender {
    private readonly HttpRequestSenderCache _senderCache;

    public HostHttpSender(HttpRequestSenderCache senderCache) {
      _senderCache = senderCache;
    }

    /// <inheritdoc />
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      using IHttpRequestSender sender = _senderCache.Get();
      return await sender.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
  }
}
