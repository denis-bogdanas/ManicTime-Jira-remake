using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.SaveWork;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>A tag timeline that holds the entries that the test supplies.</summary>
  public class TestTagTimeline : ITagTimeline {
    private readonly List<TagEntry> _entries = [];

    /// <summary>Adds an entry.</summary>
    public TestTagTimeline Add(DateTime start, DateTime end, string? note, params string[] tags) {
      _entries.Add(new TagEntry(start, end, tags, note));
      return this;
    }

    /// <summary>Removes every entry.</summary>
    public void Clear() => _entries.Clear();

    /// <inheritdoc />
    public Task<IReadOnlyList<TagEntry>> GetEntriesAsync(
        DateTime from, DateTime to, CancellationToken cancellationToken) {
      IReadOnlyList<TagEntry> entries = [.. _entries.Where(entry => entry.Start < to && entry.End > from)];
      return Task.FromResult(entries);
    }
  }
}
