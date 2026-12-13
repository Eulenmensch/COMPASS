using System.Text.RegularExpressions;

namespace COMPASS.Common.Features.ISBN;

public static partial class Patterns
{
    //ISBN expressions
    [GeneratedRegex(@"(978|979)[- ]?\d{1,5}[- ]?\d{1,7}[- ]?\d{1,6}[- ]?\d")]
    public static partial Regex ISBN();

    /// <summary>
    /// Matches an "ISBN" label followed by an ISBN-10 or ISBN-13, which may contain hyphens or dashes.
    /// Expects whitespace to be stripped from the input first.
    /// </summary>
    [GeneratedRegex(@"ISBN(?:-?1[03])?[:#]?(?<isbn>[\dX][\dX\-\u2010-\u2013]{8,16})", RegexOptions.IgnoreCase)]
    public static partial Regex LabeledISBN();
}
