namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>A piece of work in a <see cref="PushPlan"/>.</summary>
  /// <param name="Item">The work. It has a reason to skip it when there is nothing to create.</param>
  /// <param name="Worklog">The worklog to create, or null.</param>
  public record PushStep(WorkItem Item, WorklogDraft? Worklog);
}
