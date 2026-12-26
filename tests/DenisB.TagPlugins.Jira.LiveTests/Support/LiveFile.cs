using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace DenisB.TagPlugins.Jira.LiveTests.Support {
  /// <summary>The private data of the live tests, as the file <c>live-tests.local.json</c> holds it.</summary>
  public sealed record LiveFile {
    private const string _fileName = "live-tests.local.json";
    private const string _templateName = "live-tests.example.json";

    private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>The cloud id of the Jira site.</summary>
    public string? CloudId { get; init; }

    /// <summary>The URL of the Jira site.</summary>
    public string? SiteUrl { get; init; }

    /// <summary>The key of the project in which the tests create their tasks.</summary>
    public string? ProjectKey { get; init; }

    /// <summary>The access token.</summary>
    public string? AccessToken { get; init; }

    /// <summary>The refresh token.</summary>
    public string? RefreshToken { get; init; }

    /// <summary>The time in UTC at which the access token expires.</summary>
    public DateTime? ExpiresAt { get; init; }

    private static string _path => Path.Combine(
        typeof(LiveFile).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "RepositoryDir")
            .Value!,
        _fileName);

    /// <summary>Returns what keeps the tests from starting, or null when the file is complete.</summary>
    public static string? FindProblem() {
      if (!File.Exists(_path)) {
        return $"The live tests need the file {_fileName} in the repository root. Copy {_templateName} to that name "
            + "and fill in cloudId, siteUrl and projectKey.";
      }
      LiveFile file = Read();
      string[] missing = [
        .. new[] {
          (Name: "cloudId", Value: file.CloudId),
          (Name: "siteUrl", Value: file.SiteUrl),
          (Name: "projectKey", Value: file.ProjectKey),
        }.Where(field => string.IsNullOrWhiteSpace(field.Value)).Select(field => field.Name),
      ];
      return missing.Length == 0
          ? null
          : $"The file {_fileName} has no value for {string.Join(", ", missing)}. {_templateName} shows its fields.";
    }

    /// <summary>Reads the file.</summary>
    public static LiveFile Read() => JsonSerializer.Deserialize<LiveFile>(File.ReadAllText(_path), _options)!;

    /// <summary>Writes the file.</summary>
    public void Write() => File.WriteAllText(_path, JsonSerializer.Serialize(this, _options));

    /// <summary>Returns a text without the data of the file.</summary>
    public override string ToString() => _fileName;
  }
}
