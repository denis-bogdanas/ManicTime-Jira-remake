using DenisB.TagPlugins.Jira.Settings;
using ManicTime;
using Microsoft.Extensions.DependencyInjection;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Registers the services of the plugin with ManicTime.</summary>
  public class JiraServiceConfigurator : IServiceConfigurator {
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services) {
      services.AddSingleton<IConnectionStore, HostConnectionStore>();
    }
  }
}
