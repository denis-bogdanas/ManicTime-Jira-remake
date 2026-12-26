using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DenisB.TagPlugins.Jira.Client {
  /// <summary>Writes and reads the JSON of the REST calls. Names are in camel case, and null values are left out.</summary>
  public static class JsonText {
    private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web) {
      DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
      // The default also escapes characters for HTML pages, such as the plus sign of a time offset.
      Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Returns the JSON text of an object.</summary>
    public static string Write(object value) => JsonSerializer.Serialize(value, _options);

    /// <summary>Returns the content of a request.</summary>
    public static StringContent ToContent(object value) {
      return new StringContent(Write(value), Encoding.UTF8, "application/json");
    }

    /// <summary>Reads the content of an answer.</summary>
    public static T Read<T>(string json) {
      return JsonSerializer.Deserialize<T>(json, _options) ?? throw new JsonException("The answer is empty.");
    }
  }
}
