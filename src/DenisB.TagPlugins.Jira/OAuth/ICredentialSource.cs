namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>Holds the credentials of one connection, and takes the new ones after a token refresh.</summary>
  public interface ICredentialSource {
    /// <summary>Returns the current credentials.</summary>
    JiraCredentials Get();

    /// <summary>
    /// Replaces <paramref name="old"/> by <paramref name="credentials"/> and returns the credentials that hold now. When
    /// the user has signed in since <paramref name="old"/> was read, the credentials of that sign-in stay.
    /// </summary>
    JiraCredentials Replace(JiraCredentials old, JiraCredentials credentials);
  }
}
