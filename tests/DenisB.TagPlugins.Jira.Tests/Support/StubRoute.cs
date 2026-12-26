using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>
  /// The scripted answers to the requests with one method and one path. Each request takes the next answer, and the last
  /// answer repeats.
  /// </summary>
  public class StubRoute {
    private readonly List<Func<RecordedRequest, Task<StubAnswer>>> _answers = [];
    private int _next;

    public StubRoute(HttpMethod method, string path, Func<RecordedRequest, bool>? condition) {
      Method = method;
      Path = path;
      Condition = condition;
    }

    /// <summary>The method of the requests.</summary>
    public HttpMethod Method { get; }

    /// <summary>The path of the requests, without a query string. A path with <c>*</c> at the end stands for all that start so.</summary>
    public string Path { get; }

    /// <summary>A further condition, or null.</summary>
    public Func<RecordedRequest, bool>? Condition { get; }

    /// <summary>Adds an answer with a status and a body.</summary>
    public StubRoute Reply(int status, string body = "", IReadOnlyDictionary<string, string>? headers = null) {
      return Reply(_ => new StubAnswer(status, body, headers));
    }

    /// <summary>Adds an answer that is computed from the request.</summary>
    public StubRoute Reply(Func<RecordedRequest, StubAnswer> answer) {
      _answers.Add(request => Task.FromResult(answer(request)));
      return this;
    }

    /// <summary>Adds the closing of the connection without an answer.</summary>
    public StubRoute CloseConnection() => Reply(_ => StubAnswer.NoAnswer);

    /// <summary>Adds an answer that waits until the test releases <paramref name="hold"/>.</summary>
    public StubRoute ReplyHeld(StubHold hold, int status, string body = "") {
      _answers.Add(async _ => {
        await hold.WaitForReleaseAsync();
        return new StubAnswer(status, body);
      });
      return this;
    }

    /// <summary>Tells whether this route answers <paramref name="request"/>.</summary>
    public bool Matches(RecordedRequest request) {
      bool isSamePath = Path.EndsWith('*')
          ? request.Path.StartsWith(Path[..^1], StringComparison.Ordinal)
          : request.Path == Path;
      return request.Method == Method.Method && isSamePath && (Condition == null || Condition(request));
    }

    /// <summary>Returns the next answer. The caller holds the lock of the stub.</summary>
    public Func<RecordedRequest, Task<StubAnswer>> TakeAnswer() {
      if (_answers.Count == 0) {
        throw new InvalidOperationException($"The route {Method} {Path} has no answer.");
      }
      int index = Math.Min(_next, _answers.Count - 1);
      _next++;
      return _answers[index];
    }
  }
}
