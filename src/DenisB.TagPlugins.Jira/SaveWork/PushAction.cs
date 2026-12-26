namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>What a push did with a piece of work.</summary>
  public enum PushAction {
    /// <summary>The push created a worklog.</summary>
    Add,

    /// <summary>The push created nothing.</summary>
    Skip,
  }
}
