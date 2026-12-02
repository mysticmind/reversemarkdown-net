using System;
using System.Collections.Generic;
using ReverseMarkdown.Dom;

namespace ReverseMarkdown.Readability;

/// <summary>
/// The main content of a page and its metadata, as returned by
/// <see cref="ReadabilityExtensions.ExtractMainContent(Converter, string, ExtractOptions?)"/>.
/// Field names follow Readability (Firefox Reader View) and Defuddle where they overlap.
/// </summary>
public sealed class MainContent
{
    /// <summary>The main content as Markdown, in the converter's configured flavor.</summary>
    public string Markdown { get; internal set; } = "";

    /// <summary>The cleaned main-content HTML that <see cref="Markdown"/> was produced from.</summary>
    public string Html { get; internal set; } = "";

    /// <summary>The plain text of the main content, whitespace-normalized.</summary>
    public string Text { get; internal set; } = "";

    /// <summary>
    /// The parsed Markdown DOM of the content, for reshaping or chunking before rendering again
    /// with <see cref="Converter.Render(MarkdownDocument)"/>.
    /// </summary>
    public MarkdownDocument Document { get; internal set; } = null!;

    /// <summary>The article title, cleaned of a trailing " | Site Name" suffix.</summary>
    public string? Title { get; internal set; }

    /// <summary>The author or byline (Readability: <c>byline</c>).</summary>
    public string? Author { get; internal set; }

    /// <summary>A short description or excerpt (Readability: <c>excerpt</c>).</summary>
    public string? Description { get; internal set; }

    /// <summary>The site or publisher name (Defuddle: <c>site</c>).</summary>
    public string? SiteName { get; internal set; }

    /// <summary>The publication date as written in the page, usually ISO 8601.</summary>
    public string? Published { get; internal set; }

    /// <summary>The publication date parsed from <see cref="Published"/>, when it is a recognizable date.</summary>
    public DateTimeOffset? PublishedDate { get; internal set; }

    /// <summary>The content language, such as <c>en</c> or <c>en-US</c>.</summary>
    public string? Language { get; internal set; }

    /// <summary>The page's lead image (from <c>og:image</c> and similar), as an absolute URL when resolvable.</summary>
    public string? Image { get; internal set; }

    /// <summary>The page's favicon URL.</summary>
    public string? Favicon { get; internal set; }

    /// <summary>The page's canonical URL, when the page declares one.</summary>
    public string? Url { get; internal set; }

    /// <summary>The host name of the page, without a leading <c>www.</c>.</summary>
    public string? Domain { get; internal set; }

    /// <summary>The number of words in the main content.</summary>
    public int WordCount { get; internal set; }

    /// <summary>The raw JSON-LD (schema.org) blocks found in the page.</summary>
    public IReadOnlyList<string> SchemaOrg { get; internal set; } = Array.Empty<string>();

    /// <summary>
    /// The page's <c>&lt;meta&gt;</c> tags, keyed by <c>name</c> or <c>property</c> (lowercased).
    /// The first occurrence of a key wins.
    /// </summary>
    public IReadOnlyDictionary<string, string> MetaTags { get; internal set; } =
        new Dictionary<string, string>();

    /// <summary>How the content was chosen.</summary>
    public ExtractionSource Source { get; internal set; }

    /// <summary>
    /// The content-selection decision and every removal, when
    /// <see cref="ExtractOptions.Diagnostics"/> is on; otherwise <c>null</c>.
    /// </summary>
    public ExtractionDiagnostics? Diagnostics { get; internal set; }
}

/// <summary>How <see cref="MainContent"/> was chosen.</summary>
public enum ExtractionSource
{
    /// <summary><see cref="ExtractOptions.ContentSelector"/> matched.</summary>
    ContentSelector,

    /// <summary>A well-known content container (<c>article</c>, <c>main</c>, <c>.post-content</c>...) won on score.</summary>
    Candidate,

    /// <summary>No known container fit, so the best-scoring block on the page was used.</summary>
    Scoring,

    /// <summary>Nothing better was found, so the whole cleaned body was used.</summary>
    Body,
}

/// <summary>Why the extractor chose and cleaned the content the way it did.</summary>
public sealed class ExtractionDiagnostics
{
    /// <summary>A CSS path to the element chosen as the main content.</summary>
    public string ContentElement { get; internal set; } = "";

    /// <summary>The attempts made, in order, with their word counts. The last accepted one is used.</summary>
    public IReadOnlyList<ExtractionAttempt> Attempts { get; internal set; } = Array.Empty<ExtractionAttempt>();

    /// <summary>Every element removed in the accepted attempt.</summary>
    public IReadOnlyList<Removal> Removals { get; internal set; } = Array.Empty<Removal>();
}

/// <summary>One run of the pipeline. Extra runs relax the removal passes when too little text survives.</summary>
public sealed class ExtractionAttempt
{
    internal ExtractionAttempt(string description, int wordCount, bool accepted)
    {
        Description = description;
        WordCount = wordCount;
        Accepted = accepted;
    }

    /// <summary>What this attempt changed, such as "default" or "without partial selectors".</summary>
    public string Description { get; }

    /// <summary>The words in the content this attempt produced.</summary>
    public int WordCount { get; }

    /// <summary>Whether this attempt's result was kept.</summary>
    public bool Accepted { get; }

    public override string ToString() => $"{Description}: {WordCount} words{(Accepted ? " (accepted)" : "")}";
}

/// <summary>One removed element.</summary>
public sealed class Removal
{
    internal Removal(string step, string reason, string element, string text)
    {
        Step = step;
        Reason = reason;
        Element = element;
        Text = text;
    }

    /// <summary>The pass that removed it, such as <c>hidden</c>, <c>exact</c>, <c>partial</c> or <c>low-score</c>.</summary>
    public string Step { get; }

    /// <summary>The selector, keyword or score that matched.</summary>
    public string Reason { get; }

    /// <summary>A short description of the element, such as <c>div.share-bar</c>.</summary>
    public string Element { get; }

    /// <summary>The start of the element's text, for recognizing it.</summary>
    public string Text { get; }

    public override string ToString() => $"[{Step}] {Element} ({Reason}): {Text}";
}
