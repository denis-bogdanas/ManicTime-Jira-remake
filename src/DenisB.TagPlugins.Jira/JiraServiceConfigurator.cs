using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using Finkit.ManicTime.Common.TagSources;
using ManicTime;
using Microsoft.Extensions.DependencyInjection;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Registers the services of the plugin with ManicTime.</summary>
  public class JiraServiceConfigurator : IServiceConfigurator {
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services) {
      services.AddSingleton<IConnectionStore, HostConnectionStore>();
      services.AddSingleton<JiraConnections>();
      services.AddSingleton<IInformationLog, HostInformationLog>();
      services.AddSingleton<ActivityLog>();
      services.AddSingleton<HostHttpSender>();
      services.AddSingleton<IHttpSender>(provider => new LoggedHttpSender(
          provider.GetRequiredService<HostHttpSender>(), provider.GetRequiredService<ActivityLog>()));
      services.AddSingleton(JiraEndpoints.Atlassian);
      services.AddSingleton(OAuthApp.TasksFromJira);
      services.AddSingleton<IBrowser, DefaultBrowser>();
      services.AddSingleton<AccountClient>();
      services.AddSingleton<JiraSignIn>();
      services.AddSingleton<TokenRefresher>();
      services.AddSingleton<JiraRequestSender>();
      services.AddSingleton<JiraClientFactory>();
      services.AddSingleton<TaskImport>();
      services.AddSingleton<ITagSource, JiraTagSource>();
      services.AddSingleton<IDayView, HostDayView>();
      services.AddSingleton<ITagTimeline, HostTagTimeline>();
      services.AddSingleton<WorkPush>();
      services.AddSingleton<ISaveWorkDialogs, HostSaveWorkDialogs>();
      services.AddTransient<SaveWorkViewModel>();
      services.AddTransient<ImportFilterViewModel>();
      services.AddTransient<ITagSourceSettingsViewModel, JiraSettingsViewModel>();
    }
  }
}
