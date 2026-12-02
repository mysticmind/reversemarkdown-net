using System;
using ReverseMarkdown.Readability.Internal;

namespace ReverseMarkdown.Readability;

/// <summary>
/// Reader View-style main-content extraction for <see cref="Converter"/>.
/// </summary>
public static class ReadabilityExtensions
{
    /// <summary>
    /// Extracts the main content of a web page (the article, without navigation, ads, sidebars,
    /// cookie banners and other page furniture) and converts it to Markdown, along with the page's
    /// metadata. This is main-content extraction in the spirit of Firefox Reader View
    /// (Readability) and Defuddle.
    /// </summary>
    /// <param name="converter">The converter whose <see cref="Converter.Config"/> (flavor and
    /// options) is used for the Markdown. Its preprocessing steps run on the extracted content.</param>
    /// <param name="html">The full HTML of the page.</param>
    /// <param name="options">Extraction options, or <c>null</c> for the defaults.</param>
    /// <returns>The main content as Markdown, HTML and text, plus title, author, date and other metadata.</returns>
    public static MainContent ExtractMainContent(this Converter converter, string html, ExtractOptions? options = null)
    {
        if (converter is null)
        {
            throw new ArgumentNullException(nameof(converter));
        }

        if (html is null)
        {
            throw new ArgumentNullException(nameof(html));
        }

        return MainContentExtractor.Extract(converter, html, options ?? new ExtractOptions());
    }
}
