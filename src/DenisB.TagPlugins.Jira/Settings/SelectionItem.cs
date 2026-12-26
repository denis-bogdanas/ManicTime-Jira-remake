using System;
using System.ComponentModel;

namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>One line with a tick box in a list of the settings window.</summary>
  public class SelectionItem : INotifyPropertyChanged {
    private bool _isSelected;

    public SelectionItem(string id, string name, string caption, bool isEnabled) {
      Id = id;
      Name = name;
      Caption = caption;
      IsEnabled = isEnabled;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised when the item is ticked or unticked.</summary>
    public event Action? SelectionChanged;

    /// <summary>The id: a project key or a status id.</summary>
    public string Id { get; }

    /// <summary>The name of the project or of the status.</summary>
    public string Name { get; }

    /// <summary>The text of the line.</summary>
    public string Caption { get; }

    /// <summary>Whether the user can tick the item.</summary>
    public bool IsEnabled { get; }

    /// <summary>Whether the item is ticked.</summary>
    public bool IsSelected {
      get => _isSelected;
      set {
        if (_isSelected != value) {
          _isSelected = value;
          PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
          SelectionChanged?.Invoke();
        }
      }
    }
  }
}
