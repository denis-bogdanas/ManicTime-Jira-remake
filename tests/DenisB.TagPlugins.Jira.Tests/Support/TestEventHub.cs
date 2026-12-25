using System;
using System.Collections.Generic;
using System.Linq;
using Finkit.ManicTime.Common;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Passes the events that a test publishes on to the code under test.</summary>
  public class TestEventHub : IEventHub {
    private readonly List<Delegate> _callbacks = [];

    /// <inheritdoc />
    public void Publish<T>(T subject) {
      foreach (Action<T> callback in _callbacks.OfType<Action<T>>().ToArray()) {
        callback(subject);
      }
    }

    /// <inheritdoc />
    public void Subscribe<T>(Action<T> callback) => _callbacks.Add(callback);

    /// <inheritdoc />
    public void Unsubscribe<T>(Action<T> callback) => _callbacks.Remove(callback);
  }
}
