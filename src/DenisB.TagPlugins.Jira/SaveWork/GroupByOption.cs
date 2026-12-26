namespace DenisB.TagPlugins.Jira.SaveWork {
  /// <summary>How a push groups tag entries into worklogs. ManicTime stores the number of the value.</summary>
  public enum GroupByOption {
    /// <summary>One worklog per day, tag and note.</summary>
    DayTagNote = 0,

    /// <summary>One worklog per day and tag, with the notes combined.</summary>
    DayTagCombinedNotes = 1,

    /// <summary>One worklog per day and tag, without notes.</summary>
    DayTagWithoutNotes = 2,

    /// <summary>One worklog per tag entry.</summary>
    None = 3,
  }
}
