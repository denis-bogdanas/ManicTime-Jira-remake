using System;
using DenisB.TagPlugins.Jira.Client;
using Finkit.ManicTime.Client.Main.Views;

namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>The window that shows the error of a push or of one of its rows as a text that the user can copy.</summary>
  public class PushErrorViewModel : ViewModel {
    public PushErrorViewModel(Exception error) {
      Name = Texts.Get("Error");
      Text = Describe(error);
    }

    /// <summary>The text. It names the request that failed, and it holds no stack trace.</summary>
    public string Text { get; }

    private static string Describe(Exception error) {
      return error switch {
        JiraApiException refusal => string.Join(
            Environment.NewLine,
            Texts.Get("RequestRefused"),
            "",
            refusal.Answer.Request,
            $"{(int)refusal.StatusCode} {refusal.StatusCode}",
            refusal.Answer.GetErrorMessage()),
        NoAnswerException noAnswer => string.Join(
            Environment.NewLine, Texts.Get("NoAnswer"), "", noAnswer.Request, noAnswer.InnerException?.Message),
        _ => error.Message,
      };
    }
  }
}
