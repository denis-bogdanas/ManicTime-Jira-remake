using DenisB.TagPlugins.Jira.OAuth;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.OAuth {
  /// <summary>Tests of the app with which the plugin signs in.</summary>
  public class OAuthAppTest {
    /// <summary>
    /// The ports from 1024 up that the Fetch standard blocks. A browser does not open a callback URL on them.
    /// </summary>
    private static readonly int[] _blockedPorts = [
        1719, 1720, 1723, 2049, 3659, 4045, 4190, 5060, 5061, 6000, 6566, 6665, 6666, 6667, 6668, 6669, 6679, 6697,
        10080,
    ];

    [Fact]
    public void HasOnlyCallbackPortsThatABrowserOpens() {
      Assert.NotEmpty(OAuthApp.TasksFromJira.CallbackPorts);
      Assert.All(OAuthApp.TasksFromJira.CallbackPorts, port => Assert.DoesNotContain(port, _blockedPorts));
    }
  }
}
