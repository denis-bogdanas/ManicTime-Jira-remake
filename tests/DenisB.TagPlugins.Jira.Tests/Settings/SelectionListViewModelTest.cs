using System.Linq;
using DenisB.TagPlugins.Jira.Settings;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.Settings {
  /// <summary>Tests of a row with "All" and "Custom".</summary>
  public class SelectionListViewModelTest {
    private readonly SelectionListViewModel _list = new("List", "List");
    private int _changes;

    [Fact]
    public void FiltersALongList() {
      Load(["Alpha", "Beta", "Gamma", "Delta", "Epsilon", "Zeta"]);
      Assert.True(_list.HasFilter);
      _list.IsCustom = true;
      _list.AreAllSelected = false;
      _list.Filter = "ETA";
      Assert.Equal(["Beta", "Zeta"], _list.VisibleItems.Select(item => item.Caption));

      _changes = 0;
      _list.AreAllSelected = true;
      Assert.Equal(1, _changes);
      Assert.Equal(["Beta", "Zeta"], _list.GetChosen().Select(item => item.Id));
      _list.Filter = "";
      Assert.False(_list.AreAllSelected);
      Assert.Equal("(2/6 selected)", _list.SelectionText);
    }

    [Fact]
    public void OffersNoFilterForAShortList() {
      Load(["Alpha", "Beta", "Gamma", "Delta", "Epsilon"]);
      Assert.False(_list.HasFilter);
    }

    [Fact]
    public void ReportsATickOnce() {
      Load(["Alpha", "Beta"]);
      _list.IsCustom = true;
      _list.AreAllSelected = false;
      _changes = 0;
      _list.VisibleItems[0].IsSelected = true;
      Assert.Equal(1, _changes);
    }

    private void Load(string[] ids) {
      _list.SelectionChanged += () => _changes++;
      _list.Load(ids.Select(id => new SelectionItem(id, id, id, isEnabled: true)), storedIds: null);
    }
  }
}
