using System;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>
  /// The connection needs a new sign-in, because Atlassian has refused its refresh token or it has none. The plugin has
  /// already written the refusal to the log.
  /// </summary>
  public class SignInRequiredException : Exception {
    public SignInRequiredException()
        : base(Texts.Get("SignInRequired")) {
    }
  }
}
