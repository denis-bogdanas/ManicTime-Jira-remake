using System;
using System.Net.Http;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Settings;
using DenisB.TagPlugins.Jira.Tests.Support;
using Finkit.ManicTime.Common;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.SaveWork {
  /// <summary>Tests of the Save Work dialog.</summary>
  public sealed class SaveWorkViewModelTest : IDisposable {
    private static readonly DateTime _day = new(2026, 1, 8);

    private readonly CloudStub _cloud;
    private readonly PushStub _push;
    private readonly TestDayView _dayView = new() { Day = DateOnly.FromDateTime(_day) };
    private readonly TestSaveWorkDialogs _dialogs = new();
    private readonly JiraConnection _connection;

    public SaveWorkViewModelTest() {
      _push = new PushStub();
      _cloud = _push.Cloud;
      _connection = _push.Connection;
    }

    public void Dispose() => _push.Dispose();

    [Fact]
    [Case("T5.1-1")]
    public void StartsOnTheDayOfTheDayView() {
      SaveWorkViewModel dialog = CreateDialog();
      Assert.Equal("Save Tags as Work in Jira", dialog.Name);
      Assert.Equal(_day, dialog.From);
      Assert.Equal(_day, dialog.To);
      Assert.Equal("Never", dialog.LastSave);
      Assert.False(dialog.ShowConnections);
      Assert.True(dialog.SaveCommand.CanExecute);

      _dayView.Day = null;
      Assert.Equal(CloudStub.Start.Date, CreateDialog().From);
    }

    [Fact]
    [Case("T5.1-2")]
    public void DragsTheOtherDateAlong() {
      SaveWorkViewModel dialog = CreateDialog();
      dialog.From = _day.AddDays(3);
      Assert.Equal(_day.AddDays(3), dialog.To);
      dialog.To = _day.AddDays(-2);
      Assert.Equal(_day.AddDays(-2), dialog.From);
      dialog.To = _day;
      Assert.Equal(_day.AddDays(-2), dialog.From);
    }

    [Fact]
    [Case("T5.1-3")]
    public async Task RefusesMoreThanAHundredDays() {
      SaveWorkViewModel dialog = CreateDialog();
      dialog.To = _day.AddDays(100);
      Assert.False(dialog.ShowRangeWarning);
      await dialog.SaveAsync();
      Assert.Equal("Maximum sync range is 100 days", dialog.RangeWarning);
      Assert.Equal(0, _cloud.Store.SaveCount);
      Assert.Empty(_cloud.Http.Requests);

      dialog.To = _day.AddDays(99);
      await dialog.SaveAsync();
      Assert.False(dialog.ShowRangeWarning);
      Assert.Equal($"{Format(_day)} - {Format(_day.AddDays(99))}", dialog.LastSave);
    }

    [Fact]
    [Case("T5.1-7")]
    public void ShowsTheLastSaveOfTheChosenConnection() {
      _cloud.Store.Add("Second", _connection.Settings with {
        LastWorkUpdateFrom = _day,
        LastWorkUpdateTo = _day,
      });
      SaveWorkViewModel dialog = CreateDialog();
      Assert.True(dialog.ShowConnections);
      Assert.Equal("Never", dialog.LastSave);
      dialog.SelectedConnection = dialog.Connections[1];
      Assert.Equal(Format(_day), dialog.LastSave);
    }

    [Fact]
    [Case("T5.6-1")]
    public async Task ShowsTheRowsOfThePush() {
      _push.Tag("9:00", "9:30", null, "#PAY-1");
      SaveWorkViewModel dialog = CreateDialog();
      await dialog.SaveAsync();
      Assert.Single(Assert.Single(_dialogs.Reports).Rows);
      Assert.False(dialog.ShowNothingToSave);

      dialog.To = _day.AddDays(1);
      dialog.From = _day.AddDays(1);
      await dialog.SaveAsync();
      Assert.Single(_dialogs.Reports);
      Assert.True(dialog.ShowNothingToSave);
    }

    [Fact]
    [Case("T5.5-11")]
    [Case("T5.5-32")]
    public async Task ShowsTheDeletionsOfADayWithoutJiraTags() {
      _push.Worklog("PAY-1", "9:00", 30);
      SaveWorkViewModel dialog = CreateDialog();
      await dialog.SaveAsync();
      Assert.Equal(PushAction.Delete, Assert.Single(Assert.Single(_dialogs.Reports).Rows).Action);
      Assert.True(dialog.ShowNothingToSave);
    }

    [Theory]
    [Case("T5.5-26")]
    [Case("T5.5-34")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShowsAndLogsTheErrorOfAFailedRead(bool hasJiraTag) {
      SaveWorkViewModel dialog = CreateDialog();
      await dialog.SaveAsync();
      Assert.True(dialog.ShowNothingToSave);
      if (hasJiraTag) {
        _push.Tag("33:00", "33:30", null, "#PAY-1");
      }
      _cloud.Http.On(HttpMethod.Post, PushStub.SearchPath, PushStub.IsWorklogSearch).Reply(500, "broken");
      dialog.To = _day.AddDays(1);
      await dialog.SaveAsync();
      Assert.Contains("broken", Assert.Single(_dialogs.Errors).Message);
      Assert.Contains(
          "POST /rest/api/3/search/jql: StatusCode: 500", Assert.Single(_cloud.Log.GetLines(LogLevel.Error)));
      Assert.False(dialog.ShowNothingToSave);
      Assert.Equal(Format(_day), dialog.LastSave);
      Assert.True(dialog.SaveCommand.CanExecute);
      Assert.False(dialog.IsBusy);
    }

    private static string Format(DateTime day) => day.ToDateTimeString(DateTimeFormat.LongDate);

    private SaveWorkViewModel CreateDialog() {
      return new SaveWorkViewModel(
          _cloud.Connections,
          _push.Push,
          _dayView,
          _dialogs,
          _cloud.Clock,
          _cloud.Log.CreateLogger<SaveWorkViewModel>());
    }
  }
}
