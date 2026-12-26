using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira {
  /// <summary>
  /// Imports the tasks of one connection as tags. ManicTime calls <see cref="Update"/> every ten minutes, after a save of
  /// the settings and when the user refreshes the tags.
  /// </summary>
  public class JiraTagSourceInstance : BasicTagSourceInstance {
    private readonly TaskImport _taskImport;
    private readonly ILogger<JiraTagSourceInstance> _logger;

    private readonly Lock _lock = new();

    private volatile JiraTagSourceSettings _settings;
    private bool _isImporting;

    public JiraTagSourceInstance(
        TaskImport taskImport, ILogger<JiraTagSourceInstance> logger, JiraTagSourceSettings settings) {
      _logger = logger;
      _taskImport = taskImport;
      _settings = settings;
    }

    /// <inheritdoc />
    public override void UpdateSettings(ITagSourceSettings settings) {
      _settings = (JiraTagSourceSettings)settings;
    }

    /// <summary>
    /// Imports the tasks. Only one import runs at a time: a call during an import ends at once. When the settings that
    /// decide on the tasks have changed during an import, another one follows it.
    /// </summary>
    protected override void Update() {
      lock (_lock) {
        if (_isImporting) {
          return;
        }
        _isImporting = true;
      }
      while (true) {
        JiraTagSourceSettings settings = _settings;
        Exception? error = TryImport(settings);
        lock (_lock) {
          if (TaskImport.IsSameChoice(settings, _settings)) {
            _isImporting = false;
            if (error != null) {
              ExceptionDispatchInfo.Throw(error);
            }
            return;
          }
        }
      }
    }

    /// <summary>Imports the tasks and logs the error, because ManicTime does not log it for its timer.</summary>
    private Exception? TryImport(JiraTagSourceSettings settings) {
      try {
        if (TaskImport.CanLoad(settings)) {
          IReadOnlyList<TagSourceItem> items =
              _taskImport.LoadAsync(InstanceId, settings, CancellationToken.None).GetAwaiter().GetResult();
          TagSourceCache.Update(InstanceId, items, null, persist: true, defaultIsAllowed: false);
        }
        return null;
      } catch (Exception error) {
        if (error is not SignInRequiredException) {
          _logger.LogError(error, "The import of the tasks failed.");
        }
        return error;
      }
    }
  }
}
