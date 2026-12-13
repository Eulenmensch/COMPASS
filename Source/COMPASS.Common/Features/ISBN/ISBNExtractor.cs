using COMPASS.Infra.Text;
using System.Text.RegularExpressions;

namespace COMPASS.Common.Features.ISBN;

public static class ISBNExtractor
{
    /// <summary>
    /// Finds the first valid ISBN in a piece of text, such as the text of a page in a pdf.
    /// ISBN-13s are found anywhere, ISBN-10s only when they follow an "ISBN" label
    /// because a random 10-digit number passes the checksum too often.
    /// </summary>
    /// <returns>The ISBN with only digits (and a possible trailing X), or null if none was found</returns>
    public static string? FindISBN(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        //pdfs often put spaces between characters, so strip all whitespace
        string stripped = RegexConstants.Whitespace().Replace(text, "");

        foreach (Match match in Patterns.LabeledISBN().Matches(stripped))
        {
            string candidate = Normalize(match.Groups["isbn"].Value);

            // The label can be followed by either an ISBN-13 or an ISBN-10, possibly followed by other digits
            if (IsISBN13(candidate))
            {
                return candidate[..13];
            }
            if (candidate.Length >= 10 && ISBNValidator.IsValidISBN(candidate[..10]))
            {
                return candidate[..10];
            }
        }

        foreach (Match match in Patterns.ISBN().Matches(stripped))
        {
            string candidate = Normalize(match.Value);
            // The match can run into digits that follow the ISBN
            if (IsISBN13(candidate))
            {
                return candidate[..13];
            }
        }

        return null;
    }

    /// <summary>
    /// Checks if the candidate starts with a valid ISBN-13, which always starts with 978 or 979
    /// </summary>
    private static bool IsISBN13(string candidate) =>
        candidate.Length >= 13 &&
        (candidate.StartsWith("978") || candidate.StartsWith("979")) &&
        ISBNValidator.IsValidISBN(candidate[..13]);

    private static string Normalize(string isbn) =>
        new(isbn.Where(c => char.IsAsciiDigit(c) || c is 'X' or 'x')
                .Select(char.ToUpperInvariant)
                .ToArray());
}
