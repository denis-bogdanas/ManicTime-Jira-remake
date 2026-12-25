using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace DenisB.TagPlugins.Jira.Tests.Support {
  /// <summary>
  /// Loads the assemblies of ManicTime from the ManicTime installation that the build used, because a test process runs
  /// outside ManicTime and the build output holds none of them.
  /// </summary>
  internal static class HostAssemblyResolver {
    private static readonly string _libDir = Path.Combine(ReadManicTimeDir(), "Lib");

    [ModuleInitializer]
    internal static void Register() {
      AssemblyLoadContext.Default.Resolving += Resolve;
    }

    private static string ReadManicTimeDir() {
      return typeof(HostAssemblyResolver).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
          .Single(attribute => attribute.Key == "ManicTimeDir")
          .Value!;
    }

    private static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name) {
      string assemblyDir = Path.Combine(_libDir, name.Name!);
      if (!Directory.Exists(assemblyDir)) {
        return null;
      }
      string? path = Directory.GetDirectories(assemblyDir)
          .Where(dir => Version.TryParse(Path.GetFileName(dir), out _))
          .OrderByDescending(dir => Version.Parse(Path.GetFileName(dir)))
          .Select(dir => Path.Combine(dir, name.Name + ".dll"))
          .FirstOrDefault(File.Exists);
      return path == null ? null : context.LoadFromAssemblyPath(path);
    }
  }
}
