namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>The web browser of the user.</summary>
  public interface IBrowser {
    /// <summary>Opens a page.</summary>
    void Open(string url);
  }
}
