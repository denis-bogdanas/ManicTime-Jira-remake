using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.LiveTests.Support {
  /// <summary>Passes each request on and records its method, its path and the status of the answer.</summary>
  public class RecordingHttpSender(IHttpSender sender) : IHttpSender {
    private readonly ConcurrentQueue<string> _calls = new();

    /// <summary>The calls so far, such as <c>GET /rest/api/2/myself 200</c>. The path starts below the site.</summary>
    public IReadOnlyList<string> Calls => [.. _calls];

    /// <summary>Forgets the calls so far.</summary>
    public void Clear() => _calls.Clear();

    /// <inheritdoc />
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      HttpResponseMessage answer = await sender.SendAsync(request, cancellationToken).ConfigureAwait(false);
      string path = request.RequestUri!.AbsolutePath;
      int start = path.IndexOf("/rest/", System.StringComparison.Ordinal);
      _calls.Enqueue($"{request.Method} {(start < 0 ? path : path[start..])} {(int)answer.StatusCode}");
      return answer;
    }
  }
}
