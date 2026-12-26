using System;
using System.Threading.Tasks;
using DenisB.TagPlugins.Jira.LiveTests.Support;
using Xunit.Runner.InProc.SystemConsole;

namespace DenisB.TagPlugins.Jira.LiveTests {
  /// <summary>Runs the tests when the private file names a Jira site and a project.</summary>
  internal static class Program {
    private static async Task<int> Main(string[] args) {
      if (LiveFile.FindProblem() is string problem) {
        await Console.Error.WriteLineAsync(problem);
        return 1;
      }
      return await ConsoleRunner.Run(args);
    }
  }
}
