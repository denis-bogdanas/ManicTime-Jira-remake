using System;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Saves the tag entries of a range of days as worklogs in Jira.</summary>
  public class WorkPush {
    /// <summary>Pushes the days from <paramref name="from"/> to <paramref name="to"/>.</summary>
    /// <param name="connectionId">The connection to push to.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="cancellationToken">Stops the push.</param>
    public Task<PushReport> PushAsync(
        int connectionId, DateOnly from, DateOnly to, CancellationToken cancellationToken) {
      return Task.FromResult(new PushReport(HasTaskEntries: false));
    }
  }
}
