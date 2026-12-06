using System;
using System.Collections.Generic;
using System.Text;
using AngleSharp.Dom;

namespace ReverseMarkdown.Preprocessing;

// DOM helpers shared by the standardizing steps.
internal static class StandardizeDom
{
    private static readonly HashSet<string> BlockTags = new(StringComparer.Ordinal)
    {
        "address", "article", "aside", "blockquote", "dd", "div", "dl", "dt", "fieldset", "figcaption",
        "figure", "footer", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hr", "li", "main", "nav", "ol",
        "p", "pre", "section", "table", "ul",
    };

    public static bool IsBlock(IElement element) => BlockTags.Contains(element.LocalName);

    public static bool IsHeading(IElement element) =>
        element.LocalName is "h1" or "h2" or "h3" or "h4" or "h5" or "h6";

    // The lowercased class names and id of an element.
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

    // Replaces an element with its children.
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
