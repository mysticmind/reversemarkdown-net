using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AngleSharp.Dom;

namespace ReverseMarkdown.Readability.Internal;

// Text and structure measurements over the AngleSharp DOM.
internal static class DomUtil
{
    private static readonly HashSet<string> BlockTags = new(StringComparer.Ordinal)
    {
        "address", "article", "aside", "blockquote", "br", "dd", "div", "dl", "dt", "fieldset",
        "figcaption", "figure", "footer", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hr", "li",
        "main", "nav", "ol", "p", "pre", "section", "table", "tbody", "td", "tfoot", "th", "thead",
        "tr", "ul",
    };

    public static bool IsBlock(IElement element) => BlockTags.Contains(element.LocalName);

    // Text with a line break at every block boundary and whitespace runs collapsed, so words in
    // adjacent blocks never run together.
    public static string Text(IElement element)
    {
        var builder = new StringBuilder();
        AppendText(element, builder);
        var lines = builder.ToString()
            .Split('\n')
            .Select(CollapseWhitespace)
            .Where(line => line.Length > 0);
        return string.Join("\n", lines);
    }

    private static void AppendText(INode node, StringBuilder builder)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child.NodeType == NodeType.Text)
            {
                builder.Append(child.TextContent);
            }
            else if (child is IElement element)
            {
                var block = IsBlock(element);
                if (block)
                {
                    builder.Append('\n');
                }

                AppendText(element, builder);
                if (block)
                {
                    builder.Append('\n');
                }
            }
        }
    }

    public static string CollapseWhitespace(string text)
    {
        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    // Words are runs of non-space characters containing a letter or digit. CJK text has no
    // spaces, so each CJK character counts as a word, which keeps the thresholds meaningful.
    public static int CountWords(string text)
    {
        var count = 0;
        var inWord = false;
        var wordHasLetter = false;
        foreach (var c in text)
        {
            if (IsCjk(c))
            {
                if (inWord && wordHasLetter)
                {
                    count++;
                }

                inWord = false;
                wordHasLetter = false;
                count++;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (inWord && wordHasLetter)
                {
                    count++;
                }

                inWord = false;
                wordHasLetter = false;
                continue;
            }

            inWord = true;
            wordHasLetter |= char.IsLetterOrDigit(c);
        }

        if (inWord && wordHasLetter)
        {
            count++;
        }

        return count;
    }

    private static bool IsCjk(char c) =>
        c is >= '぀' and <= 'ヿ' // Hiragana, Katakana
            or >= '㐀' and <= '䶿' // CJK Extension A
            or >= '一' and <= '鿿' // CJK Unified Ideographs
            or >= '가' and <= '힯'; // Hangul syllables

    public static int CountWords(IElement element) => CountWords(element.TextContent);

    // Share of the element's text that sits inside links, from 0 to 1.
    public static double LinkDensity(IElement element)
    {
        var total = CollapseWhitespace(element.TextContent).Length;
        if (total == 0)
        {
            return 0;
        }

        var linked = element.QuerySelectorAll("a")
            .Where(a => !IsInsideAnother(a, "a"))
            .Sum(a => CollapseWhitespace(a.TextContent).Length);
        return Math.Min(1.0, (double)linked / total);
    }

    private static bool IsInsideAnother(IElement element, string tag)
    {
        for (var parent = element.ParentElement; parent is not null; parent = parent.ParentElement)
        {
            if (parent.LocalName == tag)
            {
                return true;
            }
        }

        return false;
    }

    public static int CountChar(string text, char c)
    {
        var count = 0;
        foreach (var ch in text)
        {
            if (ch == c || (c == ',' && ch is '，' or '、'))
            {
                count++;
            }
        }

        return count;
    }

    public static bool HasAncestor(IElement element, string tag)
    {
        for (var parent = element.ParentElement; parent is not null; parent = parent.ParentElement)
        {
            if (parent.LocalName == tag)
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsInsideCode(IElement element) =>
        element.LocalName is "pre" or "code" || HasAncestor(element, "pre") || HasAncestor(element, "code");

    // The lowercased class names and id of an element, for keyword matching.
    public static IEnumerable<string> ClassAndIdNames(IElement element)
    {
        var className = element.GetAttribute("class");
        if (!string.IsNullOrWhiteSpace(className))
        {
            foreach (var name in className!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                yield return name.ToLowerInvariant();
            }
        }

        var id = element.GetAttribute("id");
        if (!string.IsNullOrWhiteSpace(id))
        {
            yield return id!.Trim().ToLowerInvariant();
        }
    }

    // The first clutter segment or phrase found in the element's class names or id, or null.
    public static string? FindClutterName(IElement element)
    {
        foreach (var name in ClassAndIdNames(element))
        {
            // Names tied to a heading level ("h2-related" in Writerside) describe document
            // structure: the content related to that heading, not "related posts".
            if (name.Length > 3 && name[0] == 'h' && name[1] is >= '1' and <= '6' && name[2] is '-' or '_')
            {
                continue;
            }

            foreach (var phrase in Patterns.ClutterPhrases)
            {
                if (name.Contains(phrase, StringComparison.Ordinal))
                {
                    return phrase;
                }
            }

            var segments = name.Split('-', '_');
            for (var i = 0; i < segments.Length; i++)
            {
                // Page builders name every block "elementor-widget"; a WordPress sidebar widget
                // starts with the word ("widget", "widget_recent_entries").
                if (i > 0 && segments[i] is "widget" or "widgets")
                {
                    continue;
                }

                if (Patterns.ClutterSegments.Contains(segments[i]))
                {
                    return segments[i];
                }
            }
        }

        return null;
    }

    private static readonly HashSet<string> ArticleWords = new(StringComparer.Ordinal) { "article", "post", "entry", "story", "blog" };
    private static readonly HashSet<string> BodyWords = new(StringComparer.Ordinal) { "content", "body", "text" };

    // A class or id naming an article's body by its parts: "js-article-content", "article-text",
    // "post-body", "storyContent" style names, rather than one exact class from a list.
    public static bool HasArticleBodyName(IElement element) =>
        (element.GetAttribute("class") ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .Append(element.GetAttribute("id") ?? "")
        .Where(name => name.Length > 0)
        .Any(name =>
        {
            var parts = System.Text.RegularExpressions.Regex.Split(name, "[-_]+|(?<=[a-z])(?=[A-Z])")
                .Select(p => p.ToLowerInvariant()).ToList();
            return parts.Any(ArticleWords.Contains) && parts.Any(BodyWords.Contains) &&
                   !parts.Any(p => p is "list" or "card" or "cards" or "preview" or "teaser" or "excerpt" or "summary" or "meta" or "footer" or "header");
        });

    public static bool HasContentName(IElement element) =>
        ClassAndIdNames(element).Any(name => name.Split('-', '_').Any(Patterns.ContentSegments.Contains));

    // "div#main.post" style, for diagnostics.
    public static string Describe(IElement element)
    {
        var builder = new StringBuilder(element.LocalName);
        var id = element.GetAttribute("id");
        if (!string.IsNullOrWhiteSpace(id))
        {
            builder.Append('#').Append(id!.Trim());
        }

        var className = element.GetAttribute("class");
        if (!string.IsNullOrWhiteSpace(className))
        {
            foreach (var name in className!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(2))
            {
                builder.Append('.').Append(name);
            }
        }

        return builder.ToString();
    }

    public static string Path(IElement element)
    {
        var parts = new List<string>();
        for (IElement? current = element; current is not null; current = current.ParentElement)
        {
            parts.Add(Describe(current));
        }

        parts.Reverse();
        return string.Join(" > ", parts);
    }

    public static string Snippet(IElement element, int length = 60)
    {
        var text = CollapseWhitespace(element.TextContent);
        return text.Length <= length ? text : text.Substring(0, length) + "...";
    }

    // Replace an element with its children.
    public static void Unwrap(IElement element)
    {
        var parent = element.Parent;
        if (parent is null)
        {
            return;
        }

        while (element.FirstChild is { } child)
        {
            parent.InsertBefore(child, element);
        }

        element.Remove();
    }
}
