namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>Credentials that the settings window holds until the user confirms it.</summary>
  public class HeldCredentials : ICredentialSource {
    private volatile JiraCredentials _credentials;

    public HeldCredentials(JiraCredentials credentials) {
      _credentials = credentials;
    }

    /// <inheritdoc />
    public JiraCredentials Get() => _credentials;

    /// <inheritdoc />
    public JiraCredentials Replace(JiraCredentials old, JiraCredentials credentials) => _credentials = credentials;
  }
}
