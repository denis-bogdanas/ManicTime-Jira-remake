using System;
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

    public JiraSettingsViewModel(JiraSignIn signIn) {
      _signIn = signIn;
      ConnectCommand = new DelegateCommand(async () => await ConnectAsync()) { CanExecute = true };
      ShowCancelLongRunningTaskButton = true;
    }

    /// <summary>Starts the sign-in.</summary>
    public DelegateCommand ConnectCommand { get; }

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
    }

    /// <summary>Signs the user in, and shows the error when that fails.</summary>
    public async Task ConnectAsync() {
      IsRefreshing = true;
      IsConnected = false;
      Error = null;
      try {
        _credentials = await _signIn.SignInAsync(_cancel.Token);
        IsConnected = true;
      } catch (Exception error) {
        ApplicationLog.WriteError(error);
        Error = error;
      } finally {
        IsRefreshing = false;
      }
    }

    /// <inheritdoc />
    public override Task<bool> BeforeOk() => Task.FromResult(IsConnected && !IsRefreshing);

    /// <inheritdoc />
    public override Task OnOk() {
      if (_credentials != null) {
        Settings = (_settings with {
          AccessToken = _credentials.AccessToken,
          RefreshToken = _credentials.RefreshToken,
          ExpiresAt = _credentials.ExpiresAt,
          CloudId = _credentials.CloudId,
          Username = _credentials.AccountId,
        }).ToStored();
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
  }
}
