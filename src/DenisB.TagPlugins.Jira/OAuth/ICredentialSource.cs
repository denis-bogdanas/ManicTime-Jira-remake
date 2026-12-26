namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>Holds the credentials of one connection, and takes the new ones after a token refresh.</summary>
  public interface ICredentialSource {
    /// <summary>Returns the current credentials.</summary>
    JiraCredentials Get();

    /// <summary>Replaces the credentials.</summary>
    void Save(JiraCredentials credentials);
  }
}
