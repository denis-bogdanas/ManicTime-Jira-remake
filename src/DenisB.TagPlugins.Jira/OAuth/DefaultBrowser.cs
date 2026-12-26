using Finkit.ManicTime.Common;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>The default browser of Windows.</summary>
  public class DefaultBrowser : IBrowser {
    /// <inheritdoc />
    public void Open(string url) => ProcessLauncher.Open(url);
  }
}
