using System;
using System.Linq;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.SaveWork {
  /// <summary>Tests of the result window.</summary>
  public sealed class PushResultViewModelTest : IDisposable {
    private static readonly PushRow _added =
        new(PushStub.Day, "PAY-1", TimeSpan.FromMinutes(75), "note", PushAction.Add);

    private static readonly PushRow _skipped =
        _added with { Action = PushAction.Skip, SkipReason = SkipReason.AlreadySaved };

    private readonly TestBrowser _browser = new();
    private readonly TestSaveWorkDialogs _dialogs = new();

    public void Dispose() => _browser.Dispose();

    [Fact]
    [Case("T5.6-1")]
    public void ShowsTheColumnsOfARow() {
      PushResultViewModel window = CreateWindow(null, _added, _skipped);
      Assert.Equal("Save Tags as Work in Jira", window.Name);
      Assert.Equal("All Jira Tags saved successfully.", window.Summary);
      Assert.False(window.HasFailures);
      PushResultRow row = window.Rows[0];
      Assert.Equal(
          ("PAY-1", "1.25", "note", "Add"), (row.TaskKey, row.Duration.Split(' ')[0], row.Note, row.Action));
      Assert.Equal((false, false, "OK"), (row.HasReason, row.HasFailed, row.Result));
      Assert.Equal((true, false), (window.Rows[1].HasReason, window.Rows[1].HasFailed));
      Assert.Equal(["TaskLink1", "TaskLink2"], window.Rows.Select(row => row.TaskLinkId));
    }

    [Fact]
    [Case("T5.6-2")]
    [Case("T5.6-3")]
    public void ShowsTheReasonAndTheError() {
      var error = new InvalidOperationException("broken");
      PushResultViewModel window = CreateWindow(null, _added with { Error = error }, _skipped);
      Assert.Equal("1 of 2 Jira Tags failed to save.", window.Summary);
      Assert.True(window.HasFailures);
      Assert.Equal("Error", window.Rows[0].Result);
      window.ShowErrorCommand.Execute(window.Rows[0]);
      Assert.Same(error, Assert.Single(_dialogs.Errors));
      window.ShowReasonCommand.Execute(window.Rows[1]);
      Assert.Equal("Already saved.", Assert.Single(_dialogs.Texts));
    }

    [Theory]
    [Case("T5.1-11")]
    [Case("T5.1-13")]
    [InlineData(false, "The push was canceled. The rows show what it did before.")]
    [InlineData(true, "The push was canceled. The rows show what it did before. 1 of 1 Jira Tags failed to save.")]
    public void TellsThatThePushWasCanceled(bool hasFailed, string summary) {
      PushRow row = _added with { Error = hasFailed ? new InvalidOperationException() : null };
      var report = new PushReport(true, [row]) { FirstUnfinishedDay = PushStub.Day };
      Assert.Equal(summary, new PushResultViewModel(report, null, _browser, _dialogs).Summary);
    }

    [Theory]
    [Case("T5.6-4")]
    [InlineData("https://one.example.com")]
    [InlineData("https://one.example.com/")]
    public async Task OpensTheTaskInTheBrowser(string siteUrl) {
      PushResultViewModel window = CreateWindow(siteUrl, _added);
      window.OpenTaskCommand.Execute(window.Rows[0]);
      Assert.Equal("https://one.example.com/browse/PAY-1", await _browser.OpenedUrl);
    }

    [Fact]
    [Case("T5.6-4")]
    public void OpensNothingWithoutASiteUrl() {
      PushResultViewModel window = CreateWindow(null, _added);
      window.OpenTaskCommand.Execute(window.Rows[0]);
      Assert.False(_browser.OpenedUrl.IsCompleted);
    }

    private PushResultViewModel CreateWindow(string? siteUrl, params PushRow[] rows) {
      return new PushResultViewModel(new PushReport(HasTaskEntries: true, rows), siteUrl, _browser, _dialogs);
    }
  }
}
