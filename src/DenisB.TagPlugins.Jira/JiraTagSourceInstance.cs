using System;
using System.Collections.Generic;
using System.Threading;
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

    private volatile JiraTagSourceSettings _settings;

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

    /// <inheritdoc />
    protected override void Update() {
      JiraTagSourceSettings settings = _settings;
      if (!TaskImport.CanLoad(settings)) {
        return;
      }
      IReadOnlyList<TagSourceItem> items;
      try {
        items = _taskImport.LoadAsync(InstanceId, settings, CancellationToken.None).GetAwaiter().GetResult();
      } catch (Exception error) {
        // ManicTime does not log the error of an import that its timer started.
        _logger.LogError(error, "The import of the tasks failed.");
        throw;
      }
      TagSourceCache.Update(InstanceId, items, null, persist: true, defaultIsAllowed: false);
    }
  }
}
