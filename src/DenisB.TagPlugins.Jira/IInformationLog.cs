namespace DenisB.TagPlugins.Jira {
  /// <summary>
  /// Writes lines of the level information to the log of ManicTime. ManicTime drops such a line of a plugin's own
  /// logger, and keeps only its warnings and errors.
  /// </summary>
  public interface IInformationLog {
    /// <summary>Writes a line.</summary>
    void Write(string text);
  }
}
