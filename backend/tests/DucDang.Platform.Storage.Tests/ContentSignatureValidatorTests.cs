using System.Text;
using DucDang.Platform.Hosting.Storage;
using DucDang.Platform.Primitives.Application.Storage;

namespace DucDang.Platform.Storage.Tests;

/// <summary>
/// Verifies two-tier content-signature validation across binary/media (incl. OpenXML), text/structured UTF-8,
/// declared <c>.dat</c> metadata, and untyped legacy <c>.dat</c> executable blocking.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class ContentSignatureValidatorTests
{
    [Theory]
    [InlineData("image.png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, true)]
    [InlineData("image.png", new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x00, 0x00, 0x00, 0x00 }, false)]
    [InlineData("photo.jpeg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 }, true)]
    [InlineData("report.docx", new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00 }, true)]
    [InlineData("slides.pptx", new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00 }, true)]
    [InlineData("sheet.xlsx", new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00 }, true)]
    [InlineData("doc.pdf", new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37 }, true)]
    public void BinaryExtensions_EnforceExactLeadingMagicBytes(string key, byte[] header, bool expectedValid)
    {
        var result = ContentSignatureValidator.ValidateHeader(key, header, metadata: null);
        result.IsValid.Should().Be(expectedValid);
    }

    [Fact]
    public void TextAndHtmlExtensions_AllowValidUtf8_AndBlockExecutablesAndArchives()
    {
        ContentSignatureValidator.ValidateHeader("notes.txt", Encoding.UTF8.GetBytes("Hello UTF-8!"), null).IsValid.Should().BeTrue();
        ContentSignatureValidator.ValidateHeader("page.html", Encoding.UTF8.GetBytes("<html><body>ok</body></html>"), null).IsValid.Should().BeTrue();
        ContentSignatureValidator.ValidateHeader("data.json", Encoding.UTF8.GetBytes("{\"a\":1}"), null).IsValid.Should().BeTrue();

        // Windows PE header disguised as .txt
        ContentSignatureValidator.ValidateHeader("evil.txt", [0x4D, 0x5A, 0x90, 0x00], null).IsValid.Should().BeFalse();
        // ELF header disguised as .html
        ContentSignatureValidator.ValidateHeader("evil.html", [0x7F, 0x45, 0x4C, 0x46], null).IsValid.Should().BeFalse();
        // ZIP header disguised as .json
        ContentSignatureValidator.ValidateHeader("evil.json", [0x50, 0x4B, 0x03, 0x04], null).IsValid.Should().BeFalse();
        // Invalid UTF-8 bytes in .md
        ContentSignatureValidator.ValidateHeader("bad.md", [0xFF, 0xFE, 0xFD], null).IsValid.Should().BeFalse();
    }

    [Fact]
    public void OpaqueDatKeys_ValidateDeclaredMetadata_AndBlockUntypedExecutables()
    {
        var pdfBytes = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D };
        var peBytes = new byte[] { 0x4D, 0x5A, 0x90, 0x00 };

        ContentSignatureValidator.ValidateHeader("abc.dat", pdfBytes, new FileWriteMetadata("application/pdf", ".pdf")).IsValid.Should().BeTrue();
        ContentSignatureValidator.ValidateHeader("abc.dat", peBytes, new FileWriteMetadata("application/pdf", ".pdf")).IsValid.Should().BeFalse();
        ContentSignatureValidator.ValidateHeader("legacy.dat", peBytes, null).IsValid.Should().BeFalse();
        ContentSignatureValidator.ValidateHeader("legacy.dat", pdfBytes, null).IsValid.Should().BeTrue();
    }
}
