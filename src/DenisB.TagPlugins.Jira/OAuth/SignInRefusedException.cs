using System;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>Atlassian or the user has refused a sign-in.</summary>
  public class SignInRefusedException : Exception {
    public SignInRefusedException(string message)
        : base(message) {
    }
  }
}
