using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>Sends an HTTP request and returns the answer with its whole content.</summary>
  public interface IHttpSender {
    /// <summary>
    /// Sends <paramref name="request"/>. An answer with an error status is returned like any other answer. Throws an
    /// <see cref="HttpRequestException"/> when no answer arrives.
    /// </summary>
    Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken);
  }
}
