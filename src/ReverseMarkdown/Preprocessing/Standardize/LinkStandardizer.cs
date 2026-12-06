using System;
using System.Linq;
using AngleSharp.Dom;

namespace ReverseMarkdown.Preprocessing;

// Link shapes that have no Markdown form or are chrome rather than content.
internal static class LinkStandardizer
{
    // A link wrapping blocks (<a><h3>Title</h3><p>Summary</p></a>, a typical card) has no Markdown
    // form: a link cannot hold blocks. The link moves onto the heading inside it, and the rest
    // becomes plain content, as a reader sees it. Without a heading the link is unwrapped.
    public static void RestructureBlockLinks(IElement root)
    {
        foreach (var link in root.QuerySelectorAll("a[href]").ToList())
        {
            if (link.ParentElement is null || !link.Children.Any(StandardizeDom.IsBlock))
            {
                continue;
            }

            var heading = link.QuerySelector("h1, h2, h3, h4, h5, h6");
            if (heading is not null && heading.QuerySelector("a") is null)
            {
                var inner = link.Owner!.CreateElement("a");
                inner.SetAttribute("href", link.GetAttribute("href")!);
                var title = link.GetAttribute("title");
                if (!string.IsNullOrEmpty(title))
                {
                    inner.SetAttribute("title", title!);
                }

                while (heading.FirstChild is { } child)
                {
                    inner.AppendChild(child);
                }

                heading.AppendChild(inner);
            }

            StandardizeDom.Unwrap(link);
        }
    }

    // Permalinks: a link to a place on the same page holding only an icon or a mark (#, ¶, §, 🔗,
    // or nothing visible), inside a heading or named as a permalink or anchor. Navigation chrome,
    // not part of the heading text.
    public static void RemoveHeadingPermalinks(IElement root, Uri? pageUrl)
    {
        foreach (var link in root.QuerySelectorAll("a[href]").ToList())
        {
            if (link.QuerySelector("img") is not null)
            {
                continue;
            }

            var named = link.ClassList.Any(c => c.IndexOf("permalink", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                c.IndexOf("anchor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                c.IndexOf("headerlink", StringComparison.OrdinalIgnoreCase) >= 0);
            var inHeading = link.Ancestors<IElement>().Any(StandardizeDom.IsHeading);
            if (!named && !inHeading)
            {
                continue;
            }

            if (!PointsAtSamePage(link.GetAttribute("href")!, pageUrl))
            {
                continue;
            }

            var text = link.TextContent.Trim();
            if (text.Length == 0 || text is "#" or "¶" or "§" or "🔗" or "⚓")
            {
                link.Remove();
            }
        }
    }

    private static bool PointsAtSamePage(string href, Uri? pageUrl)
    {
        if (href.StartsWith("#", StringComparison.Ordinal))
        {
            return href.Length > 1;
        }

        return pageUrl is not null &&
               Uri.TryCreate(pageUrl, href, out var target) &&
               target.Fragment.Length > 1 &&
               string.Equals(target.GetLeftPart(UriPartial.Path), pageUrl.GetLeftPart(UriPartial.Path), StringComparison.OrdinalIgnoreCase);
    }
}
