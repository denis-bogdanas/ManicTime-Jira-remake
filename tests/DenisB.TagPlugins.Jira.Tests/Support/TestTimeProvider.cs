using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>A clock that stands still until the test moves it. Its timers fire when the test moves the clock.</summary>
  public class TestTimeProvider(DateTimeOffset now) : TimeProvider {
    private readonly Lock _lock = new();
    private readonly List<TestTimer> _timers = [];
    private DateTimeOffset _now = now;

    /// <inheritdoc />
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    /// <summary>The number of timers that wait for the clock.</summary>
    public int WaitingTimers {
      get {
        lock (_lock) {
          return _timers.Count(timer => timer.DueAt != null);
        }
      }
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() {
      lock (_lock) {
        return _now;
      }
    }

    /// <summary>Moves the clock forward and fires every timer that becomes due, in the order of their times.</summary>
    public void Advance(TimeSpan time) {
      DateTimeOffset end = GetUtcNow() + time;
      while (TakeDueTimer(end) is TestTimer timer) {
        timer.Fire();
      }
      lock (_lock) {
        _now = end;
      }
    }

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) {
      var timer = new TestTimer(this, () => callback(state));
      timer.Change(dueTime, period);
      lock (_lock) {
        _timers.Add(timer);
      }
      return timer;
    }

    private TestTimer? TakeDueTimer(DateTimeOffset end) {
      lock (_lock) {
        TestTimer? timer = _timers.Where(timer => timer.DueAt <= end).MinBy(timer => timer.DueAt);
        if (timer != null) {
          _now = timer.DueAt!.Value;
          timer.Reschedule();
        }
        return timer;
      }
    }

    /// <summary>A timer that follows the clock of its <see cref="TestTimeProvider"/>.</summary>
    private sealed class TestTimer(TestTimeProvider clock, Action callback) : ITimer {
      private TimeSpan _period = Timeout.InfiniteTimeSpan;

      public DateTimeOffset? DueAt { get; private set; }

      public bool Change(TimeSpan dueTime, TimeSpan period) {
        lock (clock._lock) {
          DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : clock._now + dueTime;
          _period = period;
        }
        return true;
      }

      public void Fire() => callback();

      public void Reschedule() {
        DueAt = _period <= TimeSpan.Zero ? null : DueAt + _period;
      }

      public void Dispose() {
        lock (clock._lock) {
          clock._timers.Remove(this);
        }
      }

      public ValueTask DisposeAsync() {
        Dispose();
        return ValueTask.CompletedTask;
      }
    }
  }
}
