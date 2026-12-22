using System.Security.Cryptography;
using System.Text;

namespace Dif.Common.AiHarness.Domain.ValueObjects;

/// <summary>SHA-256 of canonical content, used to bind a confirmation to the arguments and the state it was shown for.</summary>
public static class AiContentHash
{
    public static string Sha256Hex(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
}
