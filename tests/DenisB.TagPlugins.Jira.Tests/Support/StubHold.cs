using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Holds the answer to one request of <see cref="HttpStub"/> until the test releases it.</summary>
  public class StubHold {
    private readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the held request has arrived.</summary>
    public Task Arrived => _arrived.Task;

    /// <summary>Lets the stub send the answer.</summary>
    public void Release() => _released.TrySetResult();

    /// <summary>Reports the request to the test and waits for the release.</summary>
    public Task WaitForReleaseAsync() {
      _arrived.TrySetResult();
      return _released.Task;
    }
  }
}
