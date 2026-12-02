using System;
using System.Collections.Generic;

namespace ReverseMarkdown.Readability.Internal;

// The curated pattern lists the extractor works from. Kept deliberately small and generic: no
// per-site selectors. Pages the generic rules get wrong are handled with ExtractOptions
// (ContentSelector, RemoveSelectors, KeepSelectors), not by growing these lists site by site.
internal static class Patterns
{
    // Well-known content containers, most specific first. A match earlier in the list gets a
    // larger priority bonus, and a nested match from earlier in the list can win over its parent.
    public static readonly string[] ContentContainers =
    [
        "[itemprop=articleBody]",
        ".entry-content",
        ".post-content",
        ".article-content",
        ".article-body",
        ".post-body",
        ".story-body",
        ".markdown-body",
        "#article-body",
        "#post-content",
        "article",
        "[role=article]",
        "main",
        "[role=main]",
        "#content",
        "#main-content",
        ".main-content",
        "#main",
    ];

    // Never content, anywhere in the document. Removed before the content is chosen.
    public const string AlwaysRemove =
        "script, style, noscript, template, link, meta, object, embed, applet, canvas, dialog, " +
        "input, select, textarea, button, form[role=search], [role=search]";

    // Clutter by role or tag, removed inside the chosen content.
    public static readonly string[] ExactSelectors =
    [
        "nav",
        "aside",
        "form",
        "[role=navigation]",
        "[role=banner]",
        "[role=complementary]",
        "[role=contentinfo]",
        "[role=dialog]",
        "[role=alertdialog]",
        "[role=menu]",
        "[role=menubar]",
        "[role=toolbar]",
        "[aria-label=breadcrumb i]",
        "[aria-label=breadcrumbs i]",
        "#comments",
        "#respond",
        ".comments",
        ".comment-list",
        ".skip-link",
        ".screen-reader-shortcut",
    ];

    // Whole class or id segments that mark clutter. A class name is split on '-' and '_', and a
    // segment must equal one of these, so "share-bar" matches "share" but "shareholder" does not.
    public static readonly HashSet<string> ClutterSegments = new(StringComparer.Ordinal)
    {
        "ad", "ads", "advert", "adverts", "advertisement", "advertising", "sponsor", "sponsored",
        "promo", "promoted", "promotion", "banner",
        "share", "sharing", "shares", "social", "sharebar", "sharethis", "addthis",
        "related", "recommended", "recommendations", "trending", "popular",
        "newsletter", "subscribe", "subscription", "signup", "paywall", "upsell",
        "cookie", "cookies", "consent", "gdpr",
        "popup", "modal", "overlay", "lightbox",
        "breadcrumb", "breadcrumbs", "pagination", "pager",
        "comment", "comments", "disqus",
        "sidebar", "widget", "widgets", "toolbar", "navbar", "menu", "masthead",
        "footer", "toc", "bio", "disclaimer",
        "print", "hidden",
    };

    // Multi-segment clutter names, matched as substrings of the whole class or id.
    public static readonly string[] ClutterPhrases =
    [
        "author-bio", "author-box", "about-the-author", "share-buttons", "social-links",
        "related-posts", "related-articles", "read-next", "more-from", "table-of-contents",
        "cookie-banner", "cookie-notice", "newsletter-signup", "site-header", "site-footer",
        "site-nav", "skip-to", "more-stories", "header-nav",
    ];

    // Class or id segments that suggest real content. Used as a scoring bonus, and to protect
    // an element from the partial-selector pass.
    public static readonly HashSet<string> ContentSegments = new(StringComparer.Ordinal)
    {
        "article", "content", "entry", "post", "story", "body", "text", "prose", "markdown",
        "main", "blog", "page",
    };

    // Phrases typical of navigation and boilerplate blocks. Each one found in a short block
    // lowers its score. English only for now.
    public static readonly string[] BoilerplatePhrases =
    [
        "all rights reserved", "privacy policy", "terms of service", "terms of use",
        "cookie", "subscribe", "sign up", "newsletter", "follow us", "share this",
        "related articles", "related posts", "read more", "advertisement", "sponsored",
        "skip to content", "back to top", "log in", "sign in", "leave a comment",
        "leave a reply", "you might also like", "recommended for you",
    ];

    // Calls to action. Unlike the topic words above ("cookie", "advertisement"), which real prose
    // can be about, these mark a block as boilerplate even when it is a well-formed sentence.
    public static readonly string[] CallToActionPhrases =
    [
        "subscribe to our", "subscribe for free", "subscribe now", "subscribe to get", "subscribe to receive",
        "sign up for our", "sign up to get", "sign up to receive", "our newsletter", "thanks for reading",
        "follow us", "share this", "leave a comment", "leave a reply", "you might also like",
        "recommended for you", "all rights reserved", "skip to content", "back to top",
    ];

    // Block-level elements the low-score pass examines.
    public const string ScoredBlocks = "div, section, ul, ol, p, header, footer, table, dl";

    // Elements that make a block worth keeping even when it has little text.
    public const string MediaOrStructure = "img, picture, video, audio, figure, pre, table, math, svg, iframe";
}
