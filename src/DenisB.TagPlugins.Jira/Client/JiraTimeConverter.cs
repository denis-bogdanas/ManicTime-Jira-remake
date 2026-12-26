using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>Reads and writes a time as Jira does: with milliseconds, and with an offset without a colon.</summary>
  public class JiraTimeConverter : JsonConverter<DateTimeOffset> {
    /// <summary>Returns the text of a time, such as <c>2026-01-05T09:00:00.000+0100</c>.</summary>
    public static string Format(DateTimeOffset time) {
      return time.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", CultureInfo.InvariantCulture)
          + time.ToString("zzz", CultureInfo.InvariantCulture).Replace(":", "", StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) {
      return DateTimeOffset.Parse(reader.GetString()!, CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) {
      writer.WriteStringValue(Format(value));
    }
  }
}
