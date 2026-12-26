using System;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.LiveTests.Support {
  /// <summary>A task that a test has created. Jira deletes it with its worklogs when the test disposes of it.</summary>
  public sealed class LiveTask(LiveSite site, string key) : IAsyncDisposable {
    /// <summary>The key of the task.</summary>
    public string Key { get; } = key;

    /// <summary>The tag that names the task.</summary>
    public string Tag => "#" + Key;

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await site.DeleteTaskAsync(Key);
  }
}
