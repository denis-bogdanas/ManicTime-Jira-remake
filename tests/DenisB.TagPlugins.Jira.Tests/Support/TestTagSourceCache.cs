using System;
using System.Collections.Generic;
using System.Linq;
using Finkit.ManicTime.Common.TagSources;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Takes the place of ManicTime's tag list.</summary>
  public class TestTagSourceCache : ITagSourceCache {
    private readonly List<IReadOnlyList<TagSourceItem>> _updates = [];

    /// <summary>The lists that the plugin has handed over, the oldest first.</summary>
    public IReadOnlyList<IReadOnlyList<TagSourceItem>> Updates => _updates;

    /// <summary>The tags of the last list, with a comma between the tags of an item.</summary>
    public IEnumerable<string> Tags => _updates[^1].Select(item => string.Join(", ", item.Tags));

    /// <inheritdoc />
    public void Update(
        int sourceInstanceId,
        IEnumerable<TagSourceItem> tags,
        string? timestamp,
        bool persist,
        bool defaultIsAllowed) {
      if (!persist || defaultIsAllowed) {
        throw new ArgumentException("The list has to be stored, and its tags are not approved.");
      }
      _updates.Add([.. tags]);
    }

    /// <inheritdoc />
    public void Error(int sourceInstanceId, Exception error) {
    }
  }
}
