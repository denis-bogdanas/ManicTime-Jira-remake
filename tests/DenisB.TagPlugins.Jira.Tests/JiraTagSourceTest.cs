using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Finkit.ManicTime.Common.TagSources;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests {
  /// <summary>Tests of the saves that start an import and of those that do not.</summary>
  public sealed class JiraTagSourceTest : IDisposable {
    private readonly PushStub _push = new();
    private readonly CloudStub _cloud;
    private readonly ITagSource _source;
    private readonly int _id;

    public JiraTagSourceTest() {
      _cloud = _push.Cloud;
      _source = new JiraTagSource(
          new TestTagSourceCache(),
          _cloud.Connections,
          new TaskImport(_cloud.ClientFactory, _cloud.Log.CreateLogger<TaskImport>()),
          _cloud.Log.CreateLogger<JiraTagSourceInstance>());
      _id = _push.Connection.Id;
      _cloud.Http.On(HttpMethod.Post, PushStub.SearchPath, IsImport).Reply(200, PushStub.CreatePage(null));
      _source.InstanceAdded(_id, _push.Connection.Settings);
      _cloud.Store.Saved += connection => _source.InstanceUpdated(connection.Id, connection.Settings);
    }

    private IReadOnlyList<RecordedRequest> _imports =>
        [.. _cloud.Http.RequestsTo(HttpMethod.Post, PushStub.SearchPath).Where(IsImport)];

    public void Dispose() {
      _source.InstanceRemoved(_id);
      _push.Dispose();
    }

    [Fact]
    [Case("T4-1")]
    [Case("T5.6-5")]
    public async Task ImportsAfterASaveOfTheUserAndNotAfterAPush() {
      await _source.RefreshAsync(_id);
      int count = _imports.Count;

      _push.Tag("9:00", "9:30", null, "#PAY-1");
      await _push.PushAsync();
      JiraTagSourceSettings settings = _cloud.Connections.Update(
          _id, settings => settings with { LastWorkUpdateFrom = DateTime.UnixEpoch, ProjectModelItems = [] });
      await Task.Delay(100, TestContext.Current.CancellationToken);
      Assert.Equal(count, _imports.Count);

      // The next import uses the settings that the plugin saved.
      await _source.RefreshAsync(_id);
      Assert.Equal(count + 1, _imports.Count);
      Assert.DoesNotContain("'PAY'", PushStub.GetQuery(_imports[^1]));

      _source.InstanceUpdated(_id, settings);
      await _source.RefreshAsync(_id);
      Assert.True(_imports.Count > count + 1);
    }

    private static bool IsImport(RecordedRequest request) {
      return !PushStub.IsKeyLookup(request) && !PushStub.IsWorklogSearch(request);
    }
  }
}
