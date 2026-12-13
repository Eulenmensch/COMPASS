using COMPASS.Common.Features.Metadata.Sources;

namespace COMPASS.UnitTests.Features.Metadata;

[TestFixture]
public class PdfMetadataSourceTests
{
    [TestCase(1, new[] { 1 })]
    [TestCase(3, new[] { 1, 2, 3 })]
    [TestCase(6, new[] { 1, 2, 3, 4, 5, 6 })]
    [TestCase(100, new[] { 1, 2, 3, 4, 5, 100, 99 })]
    public void GetPagesToSearch_SearchesFirstAndLastPages(int pageCount, int[] expected)
    {
        Assert.That(PdfMetadataSource.GetPagesToSearch(pageCount), Is.EqualTo(expected));
    }

    [Test]
    public void HasCrossReferenceOffset_CompletePdf_ReturnsTrue()
    {
        using var stream = MakePdfStream("%PDF-1.7\n1 0 obj\n<<>>\nendobj\nxref\n0 1\ntrailer\n<<>>\nstartxref\n9\n%%EOF\n", padding: 5000);
        Assert.That(PdfMetadataSource.HasCrossReferenceOffset(stream), Is.True);
        Assert.That(stream.Position, Is.Zero);
    }

    [Test]
    public void HasCrossReferenceOffset_TruncatedPdf_ReturnsFalse()
    {
        using var stream = MakePdfStream("%PDF-1.7\n1 0 obj\n<<>>\nendobj\n2 0 obj\n<</Length 100>>stream\n", padding: 5000);
        Assert.That(PdfMetadataSource.HasCrossReferenceOffset(stream), Is.False);
        Assert.That(stream.Position, Is.Zero);
    }

    [Test]
    public void HasCrossReferenceOffset_TinyFile_DoesNotThrow()
    {
        using var stream = new MemoryStream("%PDF"u8.ToArray());
        Assert.That(PdfMetadataSource.HasCrossReferenceOffset(stream), Is.False);
    }

    private static MemoryStream MakePdfStream(string content, int padding)
    {
        // put the content after a lot of filler so only the end of the file matters
        string filler = new('x', padding);
        bool endsWithTrailer = content.Contains("startxref");
        string full = endsWithTrailer ? filler + content : content + filler;
        return new MemoryStream(System.Text.Encoding.ASCII.GetBytes(full));
    }
}
