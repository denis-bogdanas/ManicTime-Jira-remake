using System.Threading.Tasks;
using Finkit.ManicTime.Client.Main.Views;
using Finkit.ManicTime.Common.TagSources;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests {
  /// <summary>Checks that classes derived from base classes of ManicTime work in a test process.</summary>
  public class HostClassesTest {
    [Fact]
    public void TagSourceSettingsViewModelRaisesPropertyChanged() {
      var viewModel = new SampleSettingsViewModel();
      string? changed = null;
      viewModel.PropertyChanged += (_, e) => changed ??= e.PropertyName;

      viewModel.IsRefreshing = true;

      Assert.Equal(nameof(viewModel.IsRefreshing), changed);
    }

    [Fact]
    public void TagSourceInstanceRunsItsUpdate() {
      var instance = new SampleTagSourceInstance();

      instance.RefreshAndStartTimer();
      instance.Dispose();

      Assert.Equal(1, instance.UpdateCount);
    }

    [Fact]
    public void ViewModelCanBeCreated() {
      var viewModel = new ViewModel { IsBusy = true };

      Assert.True(viewModel.IsBusy);
    }

    private sealed class SampleSettingsViewModel : TagSourceSettingsViewModel {
      public override bool ShowStartingTags => false;

      public override void Initialize(ITagSourceSettings settings) {
      }

      public override Task<bool> BeforeOk() => Task.FromResult(true);

      public override Task OnOk() => Task.CompletedTask;
    }

    private sealed class SampleTagSourceInstance : BasicTagSourceInstance {
      public int UpdateCount { get; private set; }

      public override void UpdateSettings(ITagSourceSettings settings) {
      }

      protected override void Update() {
        UpdateCount++;
      }
    }
  }
}
