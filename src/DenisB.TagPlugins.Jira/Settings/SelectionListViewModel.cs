using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Finkit.ManicTime.Client.Main.Views;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>A row of the settings window that offers "All" or "Custom", where "Custom" shows a list to tick.</summary>
  public class SelectionListViewModel : ViewModel {
    private const int _minItemsForFilter = 6;

    private IReadOnlyList<SelectionItem> _items = [];
    private bool _isCustom;
    private bool _isChanging;
    private string _filter = "";

    public SelectionListViewModel(string id, string caption) {
      Id = id;
      Caption = caption;
    }

    /// <summary>Raised when the choice changes.</summary>
    public event Action? SelectionChanged;

    /// <summary>The start of the automation ids of the row.</summary>
    public string Id { get; }

    /// <summary>The caption of the row.</summary>
    public string Caption { get; }

    /// <summary>
    /// Whether the user chooses items from the list. A list without a tick starts with all items ticked, so that the user
    /// unticks what is not wanted.
    /// </summary>
    public bool IsCustom {
      get => _isCustom;
      set {
        if (_isCustom != value) {
          _isCustom = value;
          if (value && IsNoneSelected) {
            Select(_items, isSelected: true);
          } else {
            OnSelectionChanged();
          }
        }
      }
    }

    /// <summary>Whether the row stands for all items.</summary>
    public bool IsAll {
      get => !IsCustom;
      set => IsCustom = !value;
    }

    /// <summary>The items that match the filter.</summary>
    public IReadOnlyList<SelectionItem> VisibleItems => [.. _items.Where(MatchesFilter)];

    /// <summary>Whether the list is long enough for a filter.</summary>
    public bool HasFilter => _items.Count >= _minItemsForFilter;

    /// <summary>The text that the caption of a visible item contains.</summary>
    public string Filter {
      get => _filter;
      set {
        if (_filter != value) {
          _filter = value;
          OnPropertyChanged(nameof(Filter));
          OnPropertyChanged(nameof(VisibleItems));
          OnPropertyChanged(nameof(AreAllSelected));
        }
      }
    }

    /// <summary>Whether every visible item is ticked. A new value ticks or unticks all of them.</summary>
    public bool AreAllSelected {
      get => VisibleItems.Any(item => item.IsEnabled) && VisibleItems.All(item => item.IsSelected || !item.IsEnabled);
      set => Select(VisibleItems, value);
    }

    /// <summary>The number of ticked items, as text.</summary>
    public string SelectionText => string.Format(
        CultureInfo.CurrentCulture,
        Texts.Get("SelectionCount"),
        _items.Count(item => item.IsSelected),
        _items.Count(item => item.IsEnabled));

    /// <summary>Whether no item is ticked.</summary>
    public bool IsNoneSelected => !_items.Any(item => item.IsSelected);

    /// <summary>Whether the user chooses items from the list and has ticked none.</summary>
    public bool IsNothingChosen => IsCustom && IsNoneSelected;

    /// <summary>Shows a list, with the items ticked whose ids are stored. No stored id stands for "All".</summary>
    public void Load(IEnumerable<SelectionItem> items, IEnumerable<string>? storedIds) {
      var stored = (storedIds ?? []).ToHashSet();
      _items = [.. items];
      foreach (SelectionItem item in _items) {
        item.IsSelected = item.IsEnabled && stored.Contains(item.Id);
        item.SelectionChanged += OnSelectionChanged;
      }
      _filter = "";
      _isCustom = stored.Count > 0;
      OnPropertyChanged(nameof(Filter));
      OnPropertyChanged(nameof(HasFilter));
      OnPropertyChanged(nameof(VisibleItems));
      OnSelectionChanged();
    }

    /// <summary>Returns the ticked items, or no item for "All".</summary>
    public IEnumerable<SelectionItem> GetChosen() => _items.Where(item => IsCustom && item.IsSelected);

    private void Select(IEnumerable<SelectionItem> items, bool isSelected) {
      _isChanging = true;
      foreach (SelectionItem item in items.Where(item => item.IsEnabled)) {
        item.IsSelected = isSelected;
      }
      _isChanging = false;
      OnSelectionChanged();
    }

    private bool MatchesFilter(SelectionItem item) => item.Caption.Contains(Filter, StringComparison.OrdinalIgnoreCase);

    private void OnSelectionChanged() {
      if (_isChanging) {
        return;
      }
      OnPropertyChanged(nameof(IsCustom));
      OnPropertyChanged(nameof(IsAll));
      OnPropertyChanged(nameof(AreAllSelected));
      OnPropertyChanged(nameof(SelectionText));
      OnPropertyChanged(nameof(IsNoneSelected));
      SelectionChanged?.Invoke();
    }
  }
}
