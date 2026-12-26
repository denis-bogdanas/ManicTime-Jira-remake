using System;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Finkit.ManicTime.Common.TagSources;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.SaveWork {
  /// <summary>Tests of <see cref="SaveWorkCommand"/>.</summary>
  public class SaveWorkCommandTest {
    [Fact]
    [Case("T1.2-1")]
    public void IsEnabledOnlyWhileAConnectionExists() {
      var eventHub = new TestEventHub();
      var store = new TestConnectionStore();
      JiraConnection connection = store.Add("Jira", new JiraTagSourceSettings());
      var command = new SaveWorkCommand(eventHub, store, () => throw new InvalidOperationException());
      Assert.True(command.CanExecute);

      store.Remove(connection.Id);
      eventHub.Publish(new TagSourceCacheUpdatedEvent());
      Assert.False(command.CanExecute);

      store.Add("Jira", new JiraTagSourceSettings());
      eventHub.Publish(new TagSourceCacheUpdatedEvent());
      Assert.True(command.CanExecute);
    }
  }
}
