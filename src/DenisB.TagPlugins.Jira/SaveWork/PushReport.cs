namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>What a push did.</summary>
  /// <param name="HasTaskEntries">Whether the range holds a tag entry that names a task.</param>
  public record PushReport(bool HasTaskEntries);
}
