using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>
  /// A local HTTP server that takes the place of Jira and of the token endpoint. A test scripts the answers with
  /// <see cref="On"/> and reads the received requests from <see cref="Requests"/>. A request without a route gets the
  /// status 501.
  /// </summary>
  public sealed class HttpStub : IDisposable {
    private readonly HttpListener _listener;
    private readonly Lock _lock = new();
    private readonly List<RecordedRequest> _requests = [];
    private readonly List<StubRoute> _routes = [];

    public HttpStub() {
      (_listener, Url) = StartListener();
      _ = AcceptRequestsAsync();
    }

    /// <summary>The base URL of the stub, without a slash at the end.</summary>
    public string Url { get; }

    /// <summary>Endpoints that send every request of the plugin to this stub.</summary>
    public JiraEndpoints Endpoints => new(Url, Url);

    /// <summary>The requests received so far, in the order of arrival.</summary>
    public IReadOnlyList<RecordedRequest> Requests {
      get {
        lock (_lock) {
          return [.. _requests];
        }
      }
    }

    /// <summary>
    /// Adds a route for the requests with a method and a path, and with a further condition if one is given. A route that
    /// was added later comes first.
    /// </summary>
    public StubRoute On(HttpMethod method, string path, Func<RecordedRequest, bool>? condition = null) {
      var route = new StubRoute(method, path, condition);
      lock (_lock) {
        _routes.Insert(0, route);
      }
      return route;
    }

    /// <summary>Removes a route, so that the routes before it answer again.</summary>
    public void Remove(StubRoute route) {
      lock (_lock) {
        _routes.Remove(route);
      }
    }

    /// <summary>Returns the received requests with a method and a path.</summary>
    public IReadOnlyList<RecordedRequest> RequestsTo(HttpMethod method, string path) {
      return [.. Requests.Where(request => request.Method == method.Method && request.Path == path)];
    }

    /// <summary>Returns a port on which no program listens.</summary>
    public static int FindFreePort() {
      using var socket = new TcpListener(IPAddress.Loopback, 0);
      socket.Start();
      return ((IPEndPoint)socket.LocalEndpoint).Port;
    }

    /// <inheritdoc />
    public void Dispose() => _listener.Close();

    private static (HttpListener Listener, string Url) StartListener() {
      for (int attempt = 0; ; attempt++) {
        string url = $"http://localhost:{FindFreePort()}";
        var listener = new HttpListener();
        listener.Prefixes.Add(url + "/");
        try {
          listener.Start();
          return (listener, url);
        } catch (HttpListenerException) when (attempt < 10) {
          // Another process took the port in the meantime.
        }
      }
    }

    private static async Task<RecordedRequest> ReadRequestAsync(HttpListenerRequest request) {
      using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
      return new RecordedRequest(
          request.HttpMethod,
          request.Url!.AbsolutePath,
          request.QueryString.AllKeys.ToDictionary(key => key ?? "", key => request.QueryString[key]!),
          request.Headers.AllKeys
            .ToDictionary(key => key!, key => request.Headers[key]!, StringComparer.OrdinalIgnoreCase),
          await reader.ReadToEndAsync());
    }

    private static void SendAnswer(HttpListenerResponse response, StubAnswer answer) {
      if (answer.Status == StubAnswer.NoAnswer.Status) {
        response.Abort();
        return;
      }
      response.StatusCode = answer.Status;
      response.ContentType = "application/json";
      foreach ((string name, string value) in answer.Headers ?? new Dictionary<string, string>()) {
        response.Headers[name] = value;
      }
      response.Close(Encoding.UTF8.GetBytes(answer.Body), willBlock: false);
    }

    private async Task AcceptRequestsAsync() {
      while (true) {
        HttpListenerContext context;
        try {
          context = await _listener.GetContextAsync();
        } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) {
          return;
        }
        _ = AnswerAsync(context);
      }
    }

    private async Task AnswerAsync(HttpListenerContext context) {
      try {
        RecordedRequest request = await ReadRequestAsync(context.Request);
        Func<RecordedRequest, Task<StubAnswer>>? answer;
        lock (_lock) {
          _requests.Add(request);
          answer = _routes.FirstOrDefault(route => route.Matches(request))?.TakeAnswer();
        }
        SendAnswer(
            context.Response,
            answer == null ? new StubAnswer(501, $"The stub has no route for {request}.") : await answer(request));
      } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) {
        // The test has ended or the client has gone.
      }
    }
  }
}
