using System;
using System.Collections.Specialized;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using DenisB.TagPlugins.Jira.OAuth;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Takes the place of the browser. It opens no page and sends the requests that the test asks for.</summary>
  public sealed class TestBrowser : IBrowser, IDisposable {
    private readonly HttpClient _client = new(new SocketsHttpHandler { UseProxy = false });
    private readonly TaskCompletionSource<string> _opened =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The authorize URL that the plugin opens. The task completes when the plugin opens it.</summary>
    public Task<string> OpenedUrl => _opened.Task;

    /// <inheritdoc />
    public void Open(string url) => _opened.SetResult(url);

    /// <summary>Returns the parameters of the authorize URL.</summary>
    public async Task<NameValueCollection> GetParametersAsync() {
      return HttpUtility.ParseQueryString(new Uri(await OpenedUrl).Query);
    }

    /// <summary>Opens the callback URL with a code, as a browser does after the user has approved the plugin.</summary>
    public async Task ApproveAsync(string code = "the-code") {
      string state = (await GetParametersAsync())["state"]!;
      using HttpResponseMessage page = await OpenCallbackAsync($"code={code}&state={state}");
      page.EnsureSuccessStatusCode();
    }

    /// <summary>Opens the callback URL with a query string, as a browser does after the consent page.</summary>
    public async Task<HttpResponseMessage> OpenCallbackAsync(string query) {
      string redirectUri = (await GetParametersAsync())["redirect_uri"]!;
      return await _client.GetAsync(redirectUri + "?" + query);
    }

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();
  }
}
