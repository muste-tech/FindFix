using FindFix.Services;

namespace FindFix.Tests;

public class ImageServerTests
{
    private static byte[] Header(params byte[] bytes) => bytes;

    [Theory]
    [InlineData(".jpg")]
    [InlineData(".jpeg")]
    public void JpegMagic_IsAccepted(string ext)
    {
        Assert.True(ImageServer.LooksLikeType(Header(0xFF, 0xD8, 0xFF, 0xE0), ext));
    }

    [Fact]
    public void PngMagic_IsAccepted()
    {
        Assert.True(ImageServer.LooksLikeType(Header(0x89, 0x50, 0x4E, 0x47), ".png"));
    }

    [Fact]
    public void WebpMagic_IsAccepted()
    {
        var header = new byte[]
        {
            (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0,
            (byte)'W', (byte)'E', (byte)'B', (byte)'P'
        };
        Assert.True(ImageServer.LooksLikeType(header, ".webp"));
    }

    [Fact]
    public void PdfMagic_IsAccepted()
    {
        Assert.True(ImageServer.LooksLikeType(
            new byte[] { (byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-' }, ".pdf"));
    }

    [Theory]
    // An EXE renamed to .jpg, a script renamed to .png: extension alone used to pass.
    [InlineData(".jpg")]
    [InlineData(".png")]
    [InlineData(".pdf")]
    public void ExecutableMagic_IsRejected(string ext)
    {
        Assert.False(ImageServer.LooksLikeType(Header((byte)'M', (byte)'Z', 0x90, 0x00), ext));
        Assert.False(ImageServer.LooksLikeType(Header((byte)'<', (byte)'?', (byte)'p', (byte)'h'), ext));
    }

    [Fact]
    public void MismatchedMagic_IsRejected()
    {
        // PNG bytes claiming to be a JPEG (and vice versa).
        Assert.False(ImageServer.LooksLikeType(Header(0x89, 0x50, 0x4E, 0x47), ".jpg"));
        Assert.False(ImageServer.LooksLikeType(Header(0xFF, 0xD8, 0xFF, 0xE0), ".png"));
    }

    [Fact]
    public void ShortHeader_IsRejected()
    {
        Assert.False(ImageServer.LooksLikeType(Header(0xFF, 0xD8), ".jpg"));
        Assert.False(ImageServer.LooksLikeType(ReadOnlySpan<byte>.Empty, ".png"));
    }
}
