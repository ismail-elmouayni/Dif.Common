namespace Dif.Common.AiHarness.Application.Providers;

/// <summary>
/// An image a tool returns to the model. The media type is read from the first bytes, never from what the source claims, and only the four types
/// that every supported provider reads are accepted (JPEG, PNG, GIF, WebP).
/// </summary>
public sealed class AiImage
{
    private AiImage(string mediaType, byte[] data)
    {
        MediaType = mediaType;
        Data = data;
    }

    public string MediaType { get; }

    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>The image of these bytes, or null when they are not one of the accepted types.</summary>
    public static AiImage? TryCreate(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return MediaTypeOf(data) is { } mediaType ? new AiImage(mediaType, data) : null;
    }

    /// <summary>The bytes in base64, as the providers take them.</summary>
    public string ToBase64() => Convert.ToBase64String(Data.Span);

    private static string? MediaTypeOf(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }

        if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }

        if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8))
        {
            return "image/gif";
        }

        return data.Length >= 12 && data.StartsWith("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8) ? "image/webp" : null;
    }
}
