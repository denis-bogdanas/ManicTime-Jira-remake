using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using DenisB.TagPlugins.Jira.Client;
using Finkit.ManicTime.Client.Main.Views;
using Microsoft.Extensions.Logging;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>
  /// The rows of the settings window that decide which tasks the plugin imports, and the number of tasks that the current
  /// choices match.
  /// </summary>
  public class ImportFilterViewModel : ViewModel {
    private readonly ILogger<ImportFilterViewModel> _logger;

    private JiraClient? _client;
    private string _accountId = "";
    private bool _isLoading;
    private bool _isAssignedToMe;
    private int _count;
    private bool _isCounting;
    private bool _isCountOutdated;
    private Exception? _countError;

    public ImportFilterViewModel(ILogger<ImportFilterViewModel> logger) {
      _logger = logger;
      Projects = new SelectionListViewModel("Projects", Texts.Get("Projects"));
      Statuses = new SelectionListViewModel("Statuses", Texts.Get("TaskStatuses"));
      Projects.SelectionChanged += OnChoiceChanged;
      Statuses.SelectionChanged += OnChoiceChanged;
      ShowCountErrorCommand = new DelegateCommand(ShowCountError) { CanExecute = true };
    }

    /// <summary>The row "Projects".</summary>
    public SelectionListViewModel Projects { get; }

    /// <summary>The row "Task statuses".</summary>
    public SelectionListViewModel Statuses { get; }

    /// <summary>Whether the plugin imports only the tasks of the user.</summary>
    public bool IsAssignedToMe {
      get => _isAssignedToMe;
      set {
        if (_isAssignedToMe != value) {
          _isAssignedToMe = value;
          OnPropertyChanged(nameof(IsAssignedToMe));
          OnPropertyChanged(nameof(IsAssignedToAnybody));
          OnChoiceChanged();
        }
      }
    }

    /// <summary>Whether the plugin imports the tasks of all users.</summary>
    public bool IsAssignedToAnybody {
      get => !IsAssignedToMe;
      set => IsAssignedToMe = !value;
    }

    /// <summary>The number of tasks that the choices match.</summary>
    public int Count {
      get => _count;
      private set {
        _count = value;
        OnPropertyChanged(nameof(Count));
      }
    }

    /// <summary>Whether a count is running.</summary>
    public bool IsCounting {
      get => _isCounting;
      private set {
        _isCounting = value;
        OnPropertyChanged(nameof(IsCounting));
        OnPropertyChanged(nameof(ShowCount));
        OnPropertyChanged(nameof(ShowCapWarning));
      }
    }

    /// <summary>The error of the last count, or null.</summary>
    public Exception? CountError {
      get => _countError;
      private set {
        _countError = value;
        OnPropertyChanged(nameof(CountError));
        OnPropertyChanged(nameof(ShowCountErrorLink));
        OnPropertyChanged(nameof(ShowCount));
        OnPropertyChanged(nameof(ShowCapWarning));
      }
    }

    /// <summary>Whether the window shows the number of tasks.</summary>
    public bool ShowCount => !IsCounting && CountError == null;

    /// <summary>Whether the choices match more tasks than an import loads.</summary>
    public bool ShowCapWarning => ShowCount && Count > TaskImport.MaxTasks;

    /// <summary>The warning that an import does not load all tasks.</summary>
    public string CapWarning =>
        string.Format(CultureInfo.CurrentCulture, Texts.Get("CapWarning"), TaskImport.MaxTasks);

    /// <summary>Whether the window shows a link to the error of the last count.</summary>
    public bool ShowCountErrorLink => CountError != null;

    /// <summary>Shows the error of the last count.</summary>
    public DelegateCommand ShowCountErrorCommand { get; }

    /// <summary>The running count, or the last one.</summary>
    public Task Counting { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Reads the projects and the statuses of the site and shows the choices that are stored in
    /// <paramref name="settings"/>.
    /// </summary>
    public async Task LoadAsync(
        JiraClient client, string accountId, JiraTagSourceSettings settings, CancellationToken cancellationToken) {
      IReadOnlyList<JiraProject> projects = await client.GetProjectsAsync(cancellationToken);
      IReadOnlyList<JiraStatus> statuses = await client.GetStatusesAsync(cancellationToken);
      var projectItems = new List<SelectionItem>();
      foreach (JiraProject project in projects.OrderBy(project => project.Key, StringComparer.OrdinalIgnoreCase)) {
        bool canBrowse = await client.CanBrowseAsync(project.Key, cancellationToken);
        projectItems.Add(new SelectionItem(project.Key, project.Name, $"{project.Key} - {project.Name}", canBrowse));
      }
      IEnumerable<SelectionItem> statusItems = statuses
          .OrderBy(status => status.Name, StringComparer.OrdinalIgnoreCase)
          .Select(status => new SelectionItem(status.Id, status.Name, status.Name, isEnabled: true));

      _isLoading = true;
      _client = client;
      _accountId = accountId;
      Projects.Load(projectItems, settings.ProjectModelItems?.Select(project => project.Key));
      Statuses.Load(statusItems, settings.IssueStatusesModelItems?.Select(status => status.Id));
      IsAssignedToMe = settings.IssuesAssignedOption == IssuesAssignedOption.Assigned;
      _isLoading = false;
      OnChoiceChanged();
    }

    /// <summary>Returns the settings with the choices of the user.</summary>
    public JiraTagSourceSettings Apply(JiraTagSourceSettings settings) {
      return settings with {
        ProjectModelItems = [.. Projects.GetChosen().Select(item => new ProjectItem(item.Id, item.Name))],
        IssueStatusesModelItems = [.. Statuses.GetChosen().Select(item => new IssueStatusItem(item.Id, item.Name))],
        IssuesAssignedOption = IsAssignedToMe ? IssuesAssignedOption.Assigned : IssuesAssignedOption.All,
      };
    }

    private void ShowCountError() {
      if (CountError != null) {
        ViewHelper.ShowError(Application.Current.MainWindow, CountError);
      }
    }

    private void OnChoiceChanged() {
      _isCountOutdated = true;
      if (!_isLoading && !IsCounting) {
        Counting = UpdateCountAsync();
      }
    }

    /// <summary>
    /// Counts the tasks. One count runs at a time. When the choices change meanwhile, the count runs again, so that an
    /// answer never stands for older choices.
    /// </summary>
    private async Task UpdateCountAsync() {
      IsCounting = true;
      while (_isCountOutdated) {
        _isCountOutdated = false;
        try {
          CountError = null;
          Count = await CountAsync();
        } catch (Exception error) {
          _logger.LogError(error, "The count of the tasks failed.");
          CountError = error;
        }
      }
      IsCounting = false;
    }

    private Task<int> CountAsync() {
      if (_client == null || Projects.IsNothingChosen || Statuses.IsNothingChosen) {
        return Task.FromResult(0);
      }
      string query = IssueQuery.Create(Apply(new JiraTagSourceSettings { Username = _accountId }));
      return _client.CountIssuesAsync(query, CancellationToken.None);
    }
  }
}
