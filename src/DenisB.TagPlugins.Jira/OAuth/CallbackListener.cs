using System;
using System.Collections.Specialized;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>
  /// Waits on this computer for the callback of a sign-in, which the browser opens after the user has approved the plugin.
  /// </summary>
  public sealed class CallbackListener : IDisposable {
    private static readonly TimeSpan _maxWait = TimeSpan.FromMinutes(2);

    private readonly HttpListener _listener;
    private readonly TimeProvider _timeProvider;

    private CallbackListener(HttpListener listener, string redirectUri, TimeProvider timeProvider) {
      _listener = listener;
      RedirectUri = redirectUri;
      _timeProvider = timeProvider;
    }

    /// <summary>The callback URL on which the listener waits.</summary>
    public string RedirectUri { get; }

    /// <summary>
    /// Starts to listen on the first free callback port of an app. Throws an <see cref="InvalidOperationException"/>
    /// when other programs hold all of them.
    /// </summary>
    public static CallbackListener Start(OAuthApp app, TimeProvider timeProvider) {
      foreach (int port in app.CallbackPorts) {
        string redirectUri = $"http://localhost:{port}/jiracallback/";
        var listener = new HttpListener();
        listener.Prefixes.Add(redirectUri);
        try {
          listener.Start();
          return new CallbackListener(listener, redirectUri, timeProvider);
        } catch (HttpListenerException) {
          listener.Close();
        }
      }
      throw new InvalidOperationException(
          "The sign-in needs one of these ports, and other programs use all of them: "
              + $"{string.Join(", ", app.CallbackPorts)}. Close one of these programs and try again.");
    }

    /// <summary>
    /// Waits for the callback of the sign-in with a state, for two minutes at most, and returns the code that it carries.
    /// Any other request gets an error status and does not end the wait. Throws a <see cref="SignInRefusedException"/>
    /// when the callback carries an error, a <see cref="TimeoutException"/> when no callback arrives, and an
    /// <see cref="OperationCanceledException"/> when the user cancels the wait.
    /// </summary>
    public async Task<string> WaitForCodeAsync(string state, CancellationToken cancellationToken) {
      using var timeout = new CancellationTokenSource(_maxWait, _timeProvider);
      using var stop = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
      try {
        while (true) {
          HttpListenerContext context = await _listener.GetContextAsync().WaitAsync(stop.Token).ConfigureAwait(false);
          string? code = await AnswerAsync(context, state).ConfigureAwait(false);
          if (code != null) {
            return code;
          }
        }
      } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
        throw new OperationCanceledException("Canceled by user", cancellationToken);
      } catch (OperationCanceledException) {
        throw new TimeoutException("Jira Authentication Listener did not receive a response in given time");
      }
    }

    /// <summary>Stops the listener and frees the port.</summary>
    public void Dispose() => _listener.Close();

    private static string CreatePage(string text) {
      return $"""
          <!DOCTYPE html>
          <html>
            <head><meta charset="utf-8"><title>Tasks from Jira - reloaded</title></head>
            <body style="margin: 30px; text-align: center; font: 18px sans-serif">{WebUtility.HtmlEncode(text)}</body>
          </html>
          """;
    }

    /// <summary>Answers a request, and returns its code when it is the callback with a code.</summary>
    private static async Task<string?> AnswerAsync(HttpListenerContext context, string state) {
      NameValueCollection parameters = context.Request.QueryString;
      string? code = parameters["code"];
      string? error = parameters["error"];
      if (parameters["state"] != state || (code == null && error == null)) {
        await AnswerAsync(context.Response, HttpStatusCode.BadRequest, "This page belongs to no sign-in.")
            .ConfigureAwait(false);
        return null;
      }
      if (error != null) {
        string? description = parameters["error_description"];
        string text = description == null ? error : $"{error}: {description}";
        await AnswerAsync(context.Response, HttpStatusCode.NotFound, text).ConfigureAwait(false);
        throw new SignInRefusedException(text);
      }
      await AnswerAsync(
          context.Response, HttpStatusCode.OK, "Jira authentication successful. You may now close this page.")
          .ConfigureAwait(false);
      return code;
    }

    private static async Task AnswerAsync(HttpListenerResponse response, HttpStatusCode status, string text) {
      byte[] content = Encoding.UTF8.GetBytes(CreatePage(text));
      response.StatusCode = (int)status;
      response.ContentType = "text/html; charset=utf-8";
      response.ContentLength64 = content.Length;
      try {
        await response.OutputStream.WriteAsync(content).ConfigureAwait(false);
        response.Close();
      } catch (HttpListenerException) {
        // The browser has closed the page. The sign-in does not need the answer.
      }
    }
  }
}
