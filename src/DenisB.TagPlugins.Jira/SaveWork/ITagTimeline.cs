using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>The tag timeline of this computer.</summary>
  public interface ITagTimeline {
    /// <summary>Returns the entries that overlap the time from <paramref name="from"/> to <paramref name="to"/>.</summary>
    Task<IReadOnlyList<TagEntry>> GetEntriesAsync(DateTime from, DateTime to, CancellationToken cancellationToken);
  }
}
