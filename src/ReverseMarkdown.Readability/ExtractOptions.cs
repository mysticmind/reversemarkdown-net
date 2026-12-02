using System;
using System.Collections.Generic;

namespace ReverseMarkdown.Readability;

/// <summary>
/// Options for <see cref="ReadabilityExtensions.ExtractMainContent(Converter, string, ExtractOptions?)"/>.
/// The defaults suit most article-style pages; every removal pass can be switched off.
/// </summary>
public sealed class ExtractOptions
{
    /// <summary>
    /// The page's URL. Used to resolve relative links and image sources to absolute URLs, and as
    /// the source of <see cref="MainContent.Domain"/>. When not set, a <c>&lt;base href&gt;</c>,
    /// canonical link or <c>og:url</c> in the page is used instead.
    /// </summary>
    public Uri? BaseUrl { get; set; }

    /// <summary>
    /// A CSS selector for the content element. When it matches, scoring is skipped and that
    /// element is used as the main content. The escape hatch for pages the heuristics get wrong.
    /// </summary>
    public string? ContentSelector { get; set; }

    /// <summary>Extra CSS selectors to remove from the content, on top of the built-in ones.</summary>
    public IList<string> RemoveSelectors { get; } = new List<string>();

    /// <summary>
    /// CSS selectors for elements that must never be removed by any pass, for example a
    /// <c>.byline</c> you want to keep.
    /// </summary>
    public IList<string> KeepSelectors { get; } = new List<string>();

    /// <summary>Remove elements hidden with inline styles, <c>hidden</c> or <c>aria-hidden</c>. Default true.</summary>
    public bool RemoveHiddenElements { get; set; } = true;

    /// <summary>Remove elements matched by the built-in exact selectors (nav, ads, share bars...). Default true.</summary>
    public bool RemoveExactSelectors { get; set; } = true;

    /// <summary>
    /// Remove elements whose class or id contains a clutter keyword (<c>sidebar</c>, <c>share</c>,
    /// <c>related</c>, <c>cookie</c>...). Default true.
    /// </summary>
    public bool RemovePartialSelectors { get; set; } = true;

    /// <summary>
    /// Remove blocks inside the content that score as navigation or boilerplate (link lists,
    /// "subscribe" boxes, copyright lines). Default true.
    /// </summary>
    public bool RemoveLowScoring { get; set; } = true;

    /// <summary>Remove all images from the content. Default false.</summary>
    public bool RemoveImages { get; set; }

    /// <summary>
    /// Drop the first heading of the content when it repeats the page title, since the title is
    /// returned separately in <see cref="MainContent.Title"/>. Default true.
    /// </summary>
    public bool RemoveTitleHeading { get; set; } = true;

    /// <summary>
    /// Record every removal and the content-selection decision in <see cref="MainContent.Diagnostics"/>.
    /// Default false. Turn it on to see why a page came out wrong.
    /// </summary>
    public bool Diagnostics { get; set; }
}
