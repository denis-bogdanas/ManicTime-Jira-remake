using Finkit.ManicTime.Shared.Logging;

namespace DenisB.TagPlugins.Jira {
  /// <summary>Writes through the application log of ManicTime, whose lines of every level are kept.</summary>
  public class HostInformationLog : IInformationLog {
    /// <inheritdoc />
    public void Write(string text) => ApplicationLog.WriteInfo((object)text);
  }
}
