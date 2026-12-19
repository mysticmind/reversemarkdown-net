using AngleSharp.Dom;

namespace ReverseMarkdown.Preprocessing;

/// <summary>
/// One URL found by <see cref="HtmlPreprocessor.RewriteUrls"/>: the value, and where it was found.
/// </summary>
public sealed class UrlReference
{
    internal UrlReference(IElement element, string attribute, string url)
    {
        Element = element;
        Attribute = attribute;
        Url = url;
    }

    /// <summary>The element holding the URL, such as an <c>a</c>, <c>img</c> or <c>source</c>.</summary>
    public IElement Element { get; }

    /// <summary>
    /// The attribute holding the URL, such as <c>href</c>, <c>src</c> or <c>srcset</c>. A
    /// <c>srcset</c> is passed one candidate at a time, without its width or density descriptor.
    /// </summary>
    public string Attribute { get; }

    /// <summary>The URL as written in the page, trimmed.</summary>
    public string Url { get; }
}
