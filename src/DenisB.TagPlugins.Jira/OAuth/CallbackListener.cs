using System;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>
  /// Waits on this computer for the callback of a sign-in, which the browser opens after the user has approved the plugin.
  /// </summary>
  public class CallbackListener {
    private static readonly TimeSpan _maxWait = TimeSpan.FromMinutes(2);

    private readonly OAuthApp _app;
    private readonly TimeProvider _timeProvider;

    public CallbackListener(OAuthApp app, TimeProvider timeProvider) {
      _app = app;
      _timeProvider = timeProvider;
    }

    /// <summary>The callback URL that the authorize request names.</summary>
    public string RedirectUri => $"http://localhost:{_app.CallbackPorts[0]}/jiracallback/";

    /// <summary>
    /// Waits for the callback, for two minutes at most, answers it and returns the code that it carries. Throws a
    /// <see cref="TimeoutException"/> when no callback arrives, and an <see cref="OperationCanceledException"/> when the
    /// user cancels the wait.
    /// </summary>
    public async Task<string?> WaitForCodeAsync(CancellationToken cancellationToken) {
      using var listener = new HttpListener();
      listener.Prefixes.Add(RedirectUri);
      listener.Start();
      HttpListenerContext context = await WaitForRequestAsync(listener, cancellationToken).ConfigureAwait(false);
      string? error = context.Request.QueryString["error"];
      if (error != null) {
        await AnswerAsync(context.Response, HttpStatusCode.NotFound, error).ConfigureAwait(false);
      } else {
        await AnswerAsync(
            context.Response,
            HttpStatusCode.OK,
            CreatePage("Jira authentication successful. You may now close this page.")).ConfigureAwait(false);
      }
      return context.Request.QueryString["code"];
    }

    private static string CreatePage(string text) {
      return $"""
          <!DOCTYPE html>
          <html>
            <head><meta charset="utf-8"><title>Tasks from Jira - reloaded</title></head>
            <body style="margin: 30px; text-align: center; font: 18px sans-serif">{text}</body>
          </html>
          """;
    }

    private static async Task AnswerAsync(HttpListenerResponse response, HttpStatusCode status, string page) {
      byte[] content = Encoding.UTF8.GetBytes(page);
      response.StatusCode = (int)status;
      response.ContentType = "text/html; charset=utf-8";
      response.ContentLength64 = content.Length;
      await response.OutputStream.WriteAsync(content).ConfigureAwait(false);
      response.Close();
    }

    private async Task<HttpListenerContext> WaitForRequestAsync(
        HttpListener listener, CancellationToken cancellationToken) {
      try {
        return await listener.GetContextAsync()
            .WaitAsync(_maxWait, _timeProvider, cancellationToken)
            .ConfigureAwait(false);
      } catch (TimeoutException) {
        throw new TimeoutException("Jira Authentication Listener did not receive a response in given time");
      } catch (OperationCanceledException) {
        throw new OperationCanceledException("Canceled by user", cancellationToken);
      }
    }
  }
}
