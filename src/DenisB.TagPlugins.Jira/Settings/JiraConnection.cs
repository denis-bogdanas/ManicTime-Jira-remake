using System.Collections.Generic;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>A Jira connection that ManicTime stores.</summary>
  /// <param name="Id">The id that ManicTime gave to the connection.</param>
  /// <param name="Name">The name that the user gave to the connection.</param>
  /// <param name="Settings">The settings of the connection.</param>
  public record JiraConnection(int Id, string Name, JiraTagSourceSettings Settings) {
    /// <summary>The tags that a tag entry must carry to belong to the connection.</summary>
    public IReadOnlyList<string> StartingTags { get; init; } = [];
  }
}
