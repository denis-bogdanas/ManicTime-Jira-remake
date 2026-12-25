using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Sends requests without the HTTP sender of ManicTime and without a proxy.</summary>
  public sealed class TestHttpSender : IHttpSender, IDisposable {
    private readonly HttpClient _client = new(new SocketsHttpHandler { UseProxy = false });

    /// <inheritdoc />
    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      return _client.SendAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();
  }
}
