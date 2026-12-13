using COMPASS.Common.Features.ISBN;

namespace COMPASS.UnitTests.Features.ISBN;

[TestFixture]
public class ISBNExtractorTests
{
    [TestCase("ISBN 0-7869-1550-1", "0786915501")]
    [TestCase("ISBN: 0 7869 1550 1 $19.95 U.S.", "0786915501")]
    [TestCase("isbn 0-88038-123-x", "088038123X")]
    [TestCase("ISBN-10: 0786915501", "0786915501")]
    [TestCase("ISBN-13: 978-0-7869-1550-7", "9780786915507")]
    [TestCase("ISBN 978–0–7869–1550–7", "9780786915507")]
    [TestCase("Printed in the USA 978-0-7869-1550-7 First printing", "9780786915507")]
    [TestCase("ISBN 0-7869-1550-1 9 780786 915507", "0786915501")]
    public void FindISBN_FindsValidISBN(string text, string expected)
    {
        Assert.That(ISBNExtractor.FindISBN(text), Is.EqualTo(expected));
    }

    [TestCase("")]
    [TestCase("No numbers here")]
    // Valid ISBN-10 checksum, but without a label it could be any number
    [TestCase("Catalog number 0306406152")]
    // Labeled, but the checksum is wrong
    [TestCase("ISBN 0-7869-1550-2")]
    [TestCase("ISBN 978-0-7869-1550-8")]
    // Unlabeled ISBN-13 shape with wrong checksum
    [TestCase("978-0-7869-1550-8")]
    public void FindISBN_ReturnsNull_WhenNoValidISBN(string text)
    {
        Assert.That(ISBNExtractor.FindISBN(text), Is.Null);
    }
}
