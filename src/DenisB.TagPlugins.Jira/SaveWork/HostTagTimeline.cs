using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Finkit.ManicTime.Client.LocalActivityFetching.Messaging;
using Finkit.ManicTime.Common.Timelines;
using Finkit.ManicTime.Plugins.Activities;
using Finkit.ManicTime.Plugins.Timelines.Tags;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Reads the tag timeline of this computer from ManicTime.</summary>
  public class HostTagTimeline : ITagTimeline {
    private readonly IViewTimelineCache _timelines;
    private readonly ActivityReaderMessageClient _reader;

    public HostTagTimeline(IViewTimelineCache timelines, ActivityReaderMessageClient reader) {
      _timelines = timelines;
      _reader = reader;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TagEntry>> GetEntriesAsync(
        DateTime from, DateTime to, CancellationToken cancellationToken) {
      Activity[] activities = await _reader.GetActivitiesAsync(_timelines.LocalTagTimeline, from, to, cancellationToken)
          .ConfigureAwait(false);
      return [
        .. activities.OfType<TagActivity>().Select(activity => new TagEntry(
            activity.StartTime.DateTime,
            activity.EndTime.DateTime,
            [.. activity.Groups.Select(group => group.DisplayKey)],
            activity.Notes)),
      ];
    }
  }
}
