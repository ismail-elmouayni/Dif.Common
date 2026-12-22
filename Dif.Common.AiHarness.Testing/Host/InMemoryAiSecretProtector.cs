using System.Text;
using Dif.Common.AiHarness.Application.Ports;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>
/// A reversible protector for tests: the ciphertext is not the plaintext and decrypts back to it. It is not a real cipher and must never be used
/// outside tests.
/// </summary>
public sealed class InMemoryAiSecretProtector : IAiSecretProtector
{
    private const string _prefix = "test-protected:";

    public string Protect(string plaintext) => _prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(plaintext));

    public string Unprotect(string ciphertext)
    {
        if (!ciphertext.StartsWith(_prefix, StringComparison.Ordinal))
        {
            throw new AiSecretUnreadableException("The value is not protected by this protector.");
        }

        return Encoding.UTF8.GetString(Convert.FromBase64String(ciphertext[_prefix.Length..]));
    }
}
