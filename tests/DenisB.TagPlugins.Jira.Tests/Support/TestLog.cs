using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>Collects the lines that the plugin writes to the log of ManicTime.</summary>
  public sealed class TestLog : ILoggerFactory {
    private readonly ConcurrentQueue<(LogLevel Level, string Text)> _lines = new();

    /// <summary>Returns the lines of a level. The text of an exception belongs to its line.</summary>
    public IReadOnlyList<string> GetLines(LogLevel level) {
      return [.. _lines.Where(line => line.Level == level).Select(line => line.Text)];
    }

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new Logger(this);

    /// <inheritdoc />
    public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException();

    /// <inheritdoc />
    public void Dispose() {
    }

    /// <summary>Adds each line to the log.</summary>
    private sealed class Logger(TestLog log) : ILogger {
      public IDisposable? BeginScope<TState>(TState state)
          where TState : notnull => null;

      public bool IsEnabled(LogLevel logLevel) => true;

      public void Log<TState>(
          LogLevel logLevel,
          EventId eventId,
          TState state,
          Exception? exception,
          Func<TState, Exception?, string> formatter) {
        log._lines.Enqueue((logLevel, $"{formatter(state, exception)} {exception}".Trim()));
      }
    }
  }
}
