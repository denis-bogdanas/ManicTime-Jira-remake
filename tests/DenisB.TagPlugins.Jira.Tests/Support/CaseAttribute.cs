using System;
using System.Collections.Generic;
using Xunit.v3;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>
  /// Names the test case that a test implements, such as <c>T5.5-3</c>. The command
  /// <c>dotnet build -p:TestCase=T5.5-3</c> runs the tests of one case.
  /// </summary>
  [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
  public sealed class CaseAttribute(string id) : Attribute, ITraitAttribute {
    /// <summary>The id of the test case.</summary>
    public string Id { get; } = id;

    /// <inheritdoc />
    public IReadOnlyCollection<KeyValuePair<string, string>> GetTraits() {
      return [new KeyValuePair<string, string>("Case", Id)];
    }
  }
}
