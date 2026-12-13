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
}
