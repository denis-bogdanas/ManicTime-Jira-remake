namespace DenisB.TagPlugins.Jira.Settings {
  /// <summary>Which tasks the plugin imports. ManicTime stores the number of the value.</summary>
  public enum IssuesAssignedOption {
    /// <summary>The tasks that are assigned to the user of the connection.</summary>
    Assigned = 0,

    /// <summary>All tasks.</summary>
    All = 1,
  }
}
