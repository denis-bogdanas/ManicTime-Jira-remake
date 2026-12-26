using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace DenisB.TagPlugins.Jira.OAuth {
  /// <summary>
  /// The random values that bind one sign-in to its callback. The <see cref="State"/> shows that a callback belongs to
  /// the sign-in. The <see cref="Verifier"/> is the PKCE code verifier: without it nobody can redeem the code of the
  /// callback.
  /// </summary>
  public class SignInSecrets {
    private const int _size = 32;

    /// <summary>The state of the authorize request.</summary>
    public string State { get; } = CreateRandomText();

    /// <summary>The PKCE code verifier of the token request.</summary>
    public string Verifier { get; } = CreateRandomText();

    /// <summary>The PKCE code challenge of the authorize request, for the method S256.</summary>
    public string Challenge => Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier)));

    private static string CreateRandomText() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(_size));
  }
}
