using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>An OAuth app that is registered with Atlassian.</summary>
  /// <param name="ClientId">The client id.</param>
  /// <param name="ClientSecret">The client secret.</param>
  /// <param name="CallbackPorts">
  /// The ports of the callback URLs <c>http://localhost:&lt;port&gt;/jiracallback/</c> that are registered for the app,
  /// in the order in which the plugin tries them. Browsers refuse to open some ports, 5060 and 5061 among them.
  /// </param>
  public record OAuthApp(string ClientId, string ClientSecret, IReadOnlyList<int> CallbackPorts) {
    /// <summary>
    /// The app "Tasks from Jira - reloaded", with which the plugin signs in. Atlassian refuses a token request without
    /// the client secret, so the secret has to ship with the plugin.
    /// </summary>
    public static readonly OAuthApp TasksFromJira = new(
        ClientId: "0vqBwe99cXlRDtHj2Q5aAbgS2KcoPb9S",
        ClientSecret: "ATOAkC2rDHRbgBph_dmM82r5imwbApe6m-ak3chx1WdT58k7zCKuBAnrgHsP9PYl2d702ECAD4B5",
        CallbackPorts: [5071, 5081]);

    /// <summary>What the plugin may do in Jira. The last scope makes Atlassian hand out a refresh token.</summary>
    public const string Scopes = "read:jira-user read:jira-work write:jira-work offline_access";

    /// <summary>Returns a text without the client secret.</summary>
    public override string ToString() => $"OAuth app {ClientId}";
  }
}
