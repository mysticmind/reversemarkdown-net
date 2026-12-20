using AngleSharp.Html.Parser;

namespace ReverseMarkdown.Helpers
{
    /// <summary>
    /// Creates the parser the converter uses when the caller supplies no browsing context:
    /// AngleSharp's default parser, which registers itself as its context's only HTML parser, so
    /// fragment parsing (InnerHtml and the like) goes through the same parser.
    /// </summary>
    /// <remarks>
    /// Up to AngleSharp 1.5.2 the converter wrapped AngleSharp's attribute observer so that only
    /// attribute names with a handler reached it. AngleSharp 1.11 looks handlers up by name itself,
    /// and on real pages the plain parser is faster than the wrapped one, so the wrapper is gone.
    /// </remarks>
    internal static class HtmlParserFactory
    {
        public static HtmlParser Create() => new();
    }
}
