using System;
using System.IO;
using System.Net;
using DenisB.TagPlugins.Jira.Client;
using DenisB.TagPlugins.Jira.SaveWork;
using DenisB.TagPlugins.Jira.Tests.Support;
using Xunit;

namespace DenisB.TagPlugins.Jira.Tests.SaveWork {
  /// <summary>Tests of the window that shows the error of a push.</summary>
  public class PushErrorViewModelTest {
    private const string _request = "POST /rest/api/2/issue/PAY-1/worklog";

    [Theory]
    [Case("T5.6-3")]
    [InlineData("""{"errorMessages":["No.","Never."],"errors":{"started":"Too early."}}""", "No. Never. Too early.")]
    [InlineData("""{"errorMessages":[],"errors":{}}""", """{"errorMessages":[],"errors":{}}""")]
    [InlineData("""{"code":401,"message":"Unauthorized"}""", "Unauthorized")]
    [InlineData("""{"error":"invalid_grant","error_description":"Unknown token."}""", "Unknown token.")]
    [InlineData("<html>broken</html>", "<html>broken</html>")]
    [InlineData("[1]", "[1]")]
    public void ShowsTheStatusAndTheMessageOfJira(string content, string message) {
      var window = new PushErrorViewModel(
          new JiraApiException(new Answer(_request, HttpStatusCode.InternalServerError, content)));
      Assert.Equal(
          ["Jira refused the request.", "", _request, "500 InternalServerError", message],
          window.Text.Split(Environment.NewLine));
    }

    [Fact]
    [Case("T5.5-28")]
    public void ShowsThatJiraGaveNoAnswer() {
      var window = new PushErrorViewModel(new NoAnswerException(_request, new IOException("The line is dead.")));
      Assert.Equal(["Jira gave no answer.", "", _request, "The line is dead."], window.Text.Split(Environment.NewLine));
    }

    [Fact]
    [Case("T5.3-14")]
    [Case("T5.5-35")]
    public void ShowsThatASearchFoundTooManyTasks() {
      Assert.Matches(
          "^POST /rest/api/3/search/jql: the search returned more than 10.000 tasks",
          new PushErrorViewModel(new SearchCapException()).Text);
    }
  }
}
