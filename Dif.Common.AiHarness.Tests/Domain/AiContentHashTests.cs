using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiContentHashTests
{
    [Fact]
    public void Sha256Hex_WhenContentIsKnown_ShouldReturnItsLowercaseDigest_AC5_3()
    {
        var digest = AiContentHash.Sha256Hex("abc");

        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", digest);
    }

    [Fact]
    public void Sha256Hex_WhenContentDiffers_ShouldReturnADifferentDigest_AC5_3()
    {
        var before = AiContentHash.Sha256Hex("{\"label\":\"old\"}");
        var after = AiContentHash.Sha256Hex("{\"label\":\"new\"}");

        Assert.NotEqual(before, after);
    }
}
