using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.OAuth;
using Finkit.ManicTime.Client.Main.Views;
using Finkit.ManicTime.Common.TagSources;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>
  /// The part of ManicTime's tag source settings window that belongs to this plugin. It shows the connection form until a
  /// connection has loaded, and the connection with its import filter after that.
  /// </summary>
  public class JiraSettingsViewModel : TagSourceSettingsViewModel {
    private readonly JiraSignIn _signIn;
    private readonly JiraClientFactory _clientFactory;
    private readonly JiraConnections _connections;
    private readonly ILogger<JiraSettingsViewModel> _logger;

    private CancellationTokenSource _cancel = new();
    private ICredentialSource? _credentials;
    private Exception? _error;
    private bool _isLoaded;
    private bool _isRefreshTokenRefused;
    private bool _isDetailedLogEnabled;
    private IReadOnlyList<JiraSite> _sites = [];
    private JiraSite? _selectedSite;
    private TaskCompletionSource<JiraSite>? _siteChoice;

    public JiraSettingsViewModel(
        JiraSignIn signIn,
        JiraClientFactory clientFactory,
        JiraConnections connections,
        ImportFilterViewModel importFilter,
        ILogger<JiraSettingsViewModel> logger) {
      _signIn = signIn;
      _clientFactory = clientFactory;
      _connections = connections;
      _logger = logger;
      ImportFilter = importFilter;
      ConnectCommand = new DelegateCommand(Connect) { CanExecute = true };
      EditConnectionCommand = new DelegateCommand(EditConnection) { CanExecute = true };
      UseSiteCommand = new DelegateCommand(UseSite);
      ShowCancelLongRunningTaskButton = true;
    }

    /// <summary>Starts the sign-in.</summary>
    public DelegateCommand ConnectCommand { get; }

    /// <summary>Opens the connection form.</summary>
    public DelegateCommand EditConnectionCommand { get; }

    /// <summary>Continues the sign-in with the selected site.</summary>
    public DelegateCommand UseSiteCommand { get; }

    /// <summary>The rows that decide which tasks the plugin imports.</summary>
    public ImportFilterViewModel ImportFilter { get; }

    /// <summary>The running sign-in or load, or the last one.</summary>
    public Task Connecting { get; private set; } = Task.CompletedTask;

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

    /// <summary>The error of the last attempt to connect or to load, or null.</summary>
    public Exception? Error {
      get => _error;
      private set {
        _error = value;
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(ShowError));
      }
    }

    /// <summary>Whether the window shows <see cref="Error"/>.</summary>
    public bool ShowError => Error != null;

    /// <summary>Whether the connection has loaded. Until then the window shows the connection form.</summary>
    public bool IsLoaded {
      get => _isLoaded;
      private set {
        _isLoaded = value;
        OnPropertyChanged(nameof(IsLoaded));
        OnPropertyChanged(nameof(ShowConnectionForm));
        OnPropertyChanged(nameof(ShowStartingTags));
      }
    }

    /// <summary>Whether the window shows the connection form.</summary>
    public bool ShowConnectionForm => !IsLoaded;

    /// <summary>Whether the form offers "Try connecting again" in the place of the Connect button.</summary>
    public bool IsRefreshTokenRefused {
      get => _isRefreshTokenRefused;
      private set {
        _isRefreshTokenRefused = value;
        OnPropertyChanged(nameof(IsRefreshTokenRefused));
      }
    }

    /// <summary>Whether the plugin writes its requests and its decisions to the log of ManicTime.</summary>
    public bool IsDetailedLogEnabled {
      get => _isDetailedLogEnabled;
      set {
        _isDetailedLogEnabled = value;
        OnPropertyChanged(nameof(IsDetailedLogEnabled));
      }
    }

    /// <inheritdoc />
    public override bool ShowStartingTags => IsLoaded;

    private JiraTagSourceSettings _settings => (JiraTagSourceSettings)Settings;

    /// <inheritdoc />
    public override void Initialize(ITagSourceSettings? settings) {
      Settings = settings ?? new JiraTagSourceSettings();
      IsDetailedLogEnabled = _settings.IsDetailedLogEnabled;
      _credentials = null;
      Error = null;
      Sites = [];
      EditConnection();
      if (_settings.IsCloud && !string.IsNullOrEmpty(_settings.Username)) {
        // A stored connection keeps its tokens where an import or a push can refresh them while the window is open.
        _credentials = _connections.Find(_settings) is JiraConnection connection
            ? new StoredCredentials(_connections, connection.Id)
            : new HeldCredentials(_settings.GetCredentials());
        Connecting = RunAsync(LoadAsync);
      }
    }

    /// <summary>Signs the user in and loads the connection.</summary>
    public void Connect() {
      Connecting = RunAsync(async cancellationToken => {
        _credentials = new HeldCredentials(await SignInAsync(cancellationToken));
        await LoadAsync(cancellationToken);
      });
    }

    /// <summary>Opens the connection form.</summary>
    public void EditConnection() {
      IsRefreshTokenRefused = false;
      IsLoaded = false;
    }

    /// <summary>Continues the sign-in with <see cref="SelectedSite"/>.</summary>
    public void UseSite() {
      if (SelectedSite != null) {
        _siteChoice?.TrySetResult(SelectedSite);
      }
    }

    /// <inheritdoc />
    public override Task<bool> BeforeOk() {
      return Task.FromResult(
          IsLoaded
              && !IsRefreshing
              && !ImportFilter.Projects.IsNothingChosen
              && !ImportFilter.Statuses.IsNothingChosen);
    }

    /// <inheritdoc />
    public override Task OnOk() {
      if (_credentials != null) {
        JiraTagSourceSettings settings = ImportFilter.Apply(_settings) with {
          IsDetailedLogEnabled = IsDetailedLogEnabled,
        };
        Settings = settings.WithCredentials(_credentials.Get()).ToStored();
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

    /// <summary>Runs an action in the busy state, and shows the connection form with the error when it fails.</summary>
    private async Task RunAsync(Func<CancellationToken, Task> action) {
      CancellationToken cancellationToken = _cancel.Token;
      IsRefreshing = true;
      Error = null;
      try {
        await action(cancellationToken);
        IsRefreshTokenRefused = false;
        IsLoaded = true;
      } catch (Exception error) {
        IsLoaded = false;
        IsRefreshTokenRefused = error is SignInRequiredException;
        if (!IsRefreshTokenRefused) {
          _logger.LogError(error, "The connection to Jira failed.");
        }
        Error = cancellationToken.IsCancellationRequested ? new OperationCanceledException("Canceled by user") : error;
      } finally {
        IsRefreshing = false;
      }
    }

    private async Task LoadAsync(CancellationToken cancellationToken) {
      JiraCredentials credentials = _credentials!.Get();
      bool isSameAccount = credentials.CloudId == _settings.CloudId && credentials.AccountId == _settings.Username;
      // The projects and the statuses of another site or account would match nothing.
      JiraTagSourceSettings settings = isSameAccount
          ? _settings
          : _settings with { ProjectModelItems = null, IssueStatusesModelItems = null };
      await ImportFilter.LoadAsync(
          _clientFactory.Create(_credentials), credentials.AccountId, settings, cancellationToken);
    }

    private async Task<JiraCredentials> SignInAsync(CancellationToken cancellationToken) {
      UserGrant grant = await _signIn.AuthorizeAsync(cancellationToken);
      JiraSite site = grant.Sites.Count > 1 ? await ChooseSiteAsync(grant.Sites) : grant.Sites[0];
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
