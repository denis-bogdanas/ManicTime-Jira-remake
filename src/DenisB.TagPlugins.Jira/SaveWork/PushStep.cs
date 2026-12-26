namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>A piece of work in a <see cref="PushPlan"/>.</summary>
  /// <param name="Item">The work.</param>
  /// <param name="Worklog">The worklog that stands for it.</param>
  /// <param name="IsSaved">Whether Jira already holds the worklog.</param>
  public record PushStep(WorkItem Item, WorklogDraft Worklog, bool IsSaved);
}
