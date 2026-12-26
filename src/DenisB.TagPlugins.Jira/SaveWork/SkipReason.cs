namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>Why a push created no worklog for a piece of work. Each value is also the name of its text.</summary>
  public enum SkipReason {
    /// <summary>Jira already holds the worklog.</summary>
    AlreadySaved,

    /// <summary>Jira did not return the task.</summary>
    TaskNotReturned,

    /// <summary>The tags name more than one task.</summary>
    SeveralTasks,
  }
}
