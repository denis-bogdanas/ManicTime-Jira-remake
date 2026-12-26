using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.OAuth;
using Finkit.ManicTime.Client.Main.Views;
using Finkit.ManicTime.Common.TagSources;
using Finkit.ManicTime.Shared.Logging;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>The part of ManicTime's tag source settings window that belongs to this plugin.</summary>
  public class JiraSettingsViewModel : TagSourceSettingsViewModel {
    private readonly JiraSignIn _signIn;

    private CancellationTokenSource _cancel = new();
    private JiraCredentials? _credentials;
    private Exception? _error;
    private bool _isConnected;
    private bool _isRefreshTokenRefused;
    private IReadOnlyList<JiraSite> _sites = [];
    private JiraSite? _selectedSite;
    private TaskCompletionSource<JiraSite>? _siteChoice;

    public JiraSettingsViewModel(JiraSignIn signIn) {
      _signIn = signIn;
      ConnectCommand = new DelegateCommand(async () => await ConnectAsync()) { CanExecute = true };
      UseSiteCommand = new DelegateCommand(UseSite);
      ShowCancelLongRunningTaskButton = true;
    }

    /// <summary>Starts the sign-in.</summary>
    public DelegateCommand ConnectCommand { get; }

    /// <summary>Continues the sign-in with the selected site.</summary>
    public DelegateCommand UseSiteCommand { get; }

    /// <summary>The sites among which the user has to choose. The list is empty when there is no choice.</summary>
    public IReadOnlyList<JiraSite> Sites {
      get => _sites;
      private set {
        _sites = value;
        OnPropertyChanged(nameof(Sites));
        OnPropertyChanged(nameof(IsChoosingSite));
        ConnectCommand.CanExecute = !IsChoosingSite;
      }
    }

    /// <summary>Whether the window waits for the choice of a site.</summary>
    public bool IsChoosingSite => Sites.Count > 0;

    /// <summary>The site that the user has selected in the list, or null.</summary>
    public JiraSite? SelectedSite {
      get => _selectedSite;
      set {
        _selectedSite = value;
        OnPropertyChanged(nameof(SelectedSite));
        UseSiteCommand.CanExecute = value != null;
      }
    }

    /// <summary>The error of the last attempt to connect, or null.</summary>
    public Exception? Error {
      get => _error;
      private set {
        _error = value;
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(ShowConnectionStatus));
      }
    }

    /// <summary>Whether the user is signed in.</summary>
    public bool IsConnected {
      get => _isConnected;
      private set {
        _isConnected = value;
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(ShowConnectionStatus));
      }
    }

    /// <summary>Whether the window shows the result of the last attempt to connect.</summary>
    public bool ShowConnectionStatus => IsConnected || Error != null;

    /// <summary>Whether the form offers "Try connecting again" in the place of the Connect button.</summary>
    public bool IsRefreshTokenRefused {
      get => _isRefreshTokenRefused;
      private set {
        _isRefreshTokenRefused = value;
        OnPropertyChanged(nameof(IsRefreshTokenRefused));
      }
    }

    /// <inheritdoc />
    public override bool ShowStartingTags => true;

    private JiraTagSourceSettings _settings => (JiraTagSourceSettings)Settings;

    /// <inheritdoc />
    public override void Initialize(ITagSourceSettings? settings) {
      Settings = settings ?? new JiraTagSourceSettings();
      _credentials = null;
      Error = null;
      IsConnected = _settings.IsCloud;
      IsRefreshTokenRefused = false;
      Sites = [];
    }

    /// <summary>Signs the user in, and shows the error when that fails.</summary>
    public async Task ConnectAsync() {
      IsRefreshing = true;
      IsConnected = false;
      Error = null;
      try {
        _credentials = await SignInAsync(_cancel.Token);
        IsConnected = true;
      } catch (Exception error) {
        ApplicationLog.WriteError(error);
        Error = error;
      } finally {
        IsRefreshing = false;
      }
    }

    /// <summary>Continues the sign-in with <see cref="SelectedSite"/>.</summary>
    public void UseSite() {
      if (SelectedSite != null) {
        _siteChoice?.TrySetResult(SelectedSite);
      }
    }

    /// <inheritdoc />
    public override Task<bool> BeforeOk() => Task.FromResult(IsConnected && !IsRefreshing);

    /// <inheritdoc />
    public override Task OnOk() {
      if (_credentials != null) {
        Settings = _settings.WithCredentials(_credentials).ToStored();
      }
      return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override void OnCancelLongRunningTask() {
      CancellationTokenSource canceled = _cancel;
      _cancel = new CancellationTokenSource();
      canceled.Cancel();
      canceled.Dispose();
    }

    private async Task<JiraCredentials> SignInAsync(CancellationToken cancellationToken) {
      UserGrant grant = await _signIn.AuthorizeAsync(cancellationToken);
      JiraSite site = grant.Sites.Count > 1
          ? await ChooseSiteAsync(grant.Sites)
          : grant.Sites[0];
      return await _signIn.OpenSiteAsync(grant, site, cancellationToken);
    }

    /// <summary>Shows the sites. The user can operate the window until one is chosen.</summary>
    private async Task<JiraSite> ChooseSiteAsync(IReadOnlyList<JiraSite> sites) {
      _siteChoice = new TaskCompletionSource<JiraSite>();
      SelectedSite = null;
      Sites = sites;
      IsRefreshing = false;
      JiraSite site = await _siteChoice.Task;
      Sites = [];
      IsRefreshing = true;
      return site;
    }
  }
}
