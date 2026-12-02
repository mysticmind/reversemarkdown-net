using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using AngleSharp.Dom;

namespace ReverseMarkdown.Readability.Internal;

internal sealed class PageMetadata
{
    public string? Title;
    public string? Author;
    public string? Description;
    public string? SiteName;
    public string? Published;
    public DateTimeOffset? PublishedDate;
    public string? Language;
    public string? Image;
    public string? Favicon;
    public string? Url;
    public string? Domain;
    public Uri? BaseUrl;
    public List<string> SchemaOrg = new();
    public Dictionary<string, string> MetaTags = new(StringComparer.Ordinal);
}

// Reads page metadata. Each field takes the first non-empty value from a fixed precedence list,
// most specific source first: OpenGraph and article tags, then JSON-LD, then plain meta tags, then
// the document itself.
internal static class MetadataExtractor
{
    private static readonly HashSet<string> ArticleTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Article", "NewsArticle", "BlogPosting", "TechArticle", "ScholarlyArticle", "Report",
        "AnalysisNewsArticle", "OpinionNewsArticle", "ReviewNewsArticle", "SocialMediaPosting",
        "DiscussionForumPosting", "WebPage", "Recipe", "HowTo", "QAPage",
    };

    private static readonly string[] TitleSeparators = [" | ", " - ", " – ", " — ", " · ", " :: ", " / ", " » "];

    public static PageMetadata Extract(IDocument document, Uri? baseUrl)
    {
        var meta = new PageMetadata();
        ReadMetaTags(document, meta.MetaTags);

        var schemaNodes = ReadJsonLd(document, meta.SchemaOrg);
        // Select as nullable: FirstOrDefault on a JsonElement list yields an Undefined element, not null.
        var article = schemaNodes.Where(IsArticle).Select(n => (JsonElement?)n).FirstOrDefault();
        var website = schemaNodes.Where(n => TypeIs(n, "WebSite")).Select(n => (JsonElement?)n).FirstOrDefault();

        meta.Url = First(
            document.QuerySelector("link[rel=canonical]")?.GetAttribute("href"),
            Tag(meta, "og:url"));

        meta.BaseUrl = baseUrl
            ?? AbsoluteUri(document.QuerySelector("base[href]")?.GetAttribute("href"), null)
            ?? AbsoluteUri(meta.Url, null);

        meta.SiteName = First(
            Tag(meta, "og:site_name"),
            StringAt(article, "publisher", "name"),
            StringAt(website, "name"),
            Tag(meta, "application-name"),
            Tag(meta, "twitter:site")?.TrimStart('@'));

        // The second-level domain name ("wikipedia" for en.wikipedia.org), to recognize a site
        // suffix on the title when the page does not name its site.
        var siteHost = (meta.BaseUrl ?? AbsoluteUri(meta.Url, null))?.Host;
        var domainLabel = siteHost is null ? null : DomainLabel(siteHost);

        // Titles from og:title, twitter:title and JSON-LD are usually just the headline, so only a
        // part naming the site is trimmed from them. The <title> element usually carries a
        // " | Site" suffix, so there a short trailing part is trimmed too. A "title" that is only
        // the brand (og:title = site name) is not a title.
        var headline = new[]
            {
                Tag(meta, "og:title"), Tag(meta, "twitter:title"), StringAt(article, "headline"),
                StringAt(article, "name"), Tag(meta, "title"),
            }
            .Select(t => First(t))
            .FirstOrDefault(t => t is not null && !IsBrand(t, meta.SiteName, domainLabel));
        var h1Text = First(document.QuerySelector("h1")?.TextContent) is { } h ? DomUtil.CollapseWhitespace(h) : null;
        if (headline is not null)
        {
            meta.Title = CleanTitle(DomUtil.CollapseWhitespace(headline), meta.SiteName, trimShortSuffix: false, domainLabel, h1Text);
        }
        else if (First(document.Title) is { } documentTitle && !IsBrand(documentTitle, meta.SiteName, domainLabel))
        {
            meta.Title = CleanTitle(DomUtil.CollapseWhitespace(documentTitle), meta.SiteName, trimShortSuffix: true, domainLabel, h1Text);
        }
        else if (h1Text is not null)
        {
            meta.Title = h1Text;
        }

        // A home or listing page's title is often just the brand, and that is still its title.
        meta.Title ??= First(Tag(meta, "og:title"), document.Title) is { } brand ? DomUtil.CollapseWhitespace(brand) : null;

        // Visible bylines rank above social handles: "@gruber" is an account, not a name.
        var handle = Tag(meta, "twitter:creator");
        meta.Author = CleanAuthor(First(
            NotUrl(Tag(meta, "author")),
            NotUrl(Tag(meta, "article:author")),
            AuthorFromSchema(article),
            Tag(meta, "byl"),
            Tag(meta, "parsely-author"),
            Tag(meta, "dc.creator"),
            Tag(meta, "citation_author"),
            document.QuerySelector("[rel=author]")?.TextContent,
            ShortText(document.QuerySelector("[itemprop=author]")),
            ShortText(document.QuerySelector(".byline, .author, .post-author, [class*=byline]")),
            BylineNearHeading(document),
            handle is not null && !handle.StartsWith("@", StringComparison.Ordinal) ? handle : null,
            handle));

        meta.Description = First(
            Tag(meta, "og:description"),
            Tag(meta, "description"),
            Tag(meta, "twitter:description"),
            StringAt(article, "description"));

        meta.Published = First(
            StringAt(article, "datePublished"),
            Tag(meta, "article:published_time"),
            Tag(meta, "datepublished"),
            Tag(meta, "date"),
            Tag(meta, "pubdate"),
            Tag(meta, "publish-date"),
            Tag(meta, "dc.date"),
            Tag(meta, "citation_publication_date"),
            document.QuerySelector("[itemprop=datePublished]")?.GetAttribute("content"),
            TimeNearHeading(document),
            DateTextNearHeading(document));
        meta.PublishedDate = ParseDate(meta.Published);

        meta.Language = NormalizeLanguage(First(
            document.DocumentElement?.GetAttribute("lang"),
            Tag(meta, "content-language"),
            StringAt(article, "inLanguage"),
            Tag(meta, "og:locale")));

        meta.Image = AbsoluteString(First(
            Tag(meta, "og:image"),
            Tag(meta, "og:image:url"),
            Tag(meta, "twitter:image"),
            Tag(meta, "twitter:image:src"),
            ImageFromSchema(article)), meta.BaseUrl);

        meta.Favicon = AbsoluteString(First(
            document.QuerySelector("link[rel~=icon]")?.GetAttribute("href"),
            document.QuerySelector("link[rel=apple-touch-icon]")?.GetAttribute("href")), meta.BaseUrl)
            ?? (meta.BaseUrl is null ? null : new Uri(meta.BaseUrl, "/favicon.ico").AbsoluteUri);

        meta.Url = AbsoluteString(meta.Url, meta.BaseUrl);

        var host = meta.BaseUrl?.Host ?? AbsoluteUri(meta.Url, null)?.Host;
        if (!string.IsNullOrEmpty(host))
        {
            meta.Domain = host!.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host.Substring(4) : host;
        }

        return meta;
    }

    private static void ReadMetaTags(IDocument document, Dictionary<string, string> tags)
    {
        foreach (var element in document.QuerySelectorAll("meta"))
        {
            var key = element.GetAttribute("property")
                ?? element.GetAttribute("name")
                ?? element.GetAttribute("itemprop")
                ?? element.GetAttribute("http-equiv");
            var value = element.GetAttribute("content");
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            key = key!.Trim().ToLowerInvariant();
            if (!tags.ContainsKey(key))
            {
                tags[key] = value!.Trim();
            }
        }
    }

    private static string? Tag(PageMetadata meta, string key) =>
        meta.MetaTags.TryGetValue(key, out var value) ? value : null;

    // Parses every JSON-LD block, flattening @graph and top-level arrays into one list of objects.
    // Malformed blocks are kept in SchemaOrg as raw text but otherwise ignored.
    private static List<JsonElement> ReadJsonLd(IDocument document, List<string> raw)
    {
        var nodes = new List<JsonElement>();
        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json' i]"))
        {
            var json = script.TextContent.Trim();
            if (json.Length == 0)
            {
                continue;
            }

            raw.Add(json);
            try
            {
                using var parsed = JsonDocument.Parse(json, new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip,
                });
                Flatten(parsed.RootElement.Clone(), nodes);
            }
            catch (JsonException)
            {
            }
        }

        return nodes;
    }

    private static void Flatten(JsonElement element, List<JsonElement> nodes)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Flatten(item, nodes);
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            nodes.Add(element);
            if (element.TryGetProperty("@graph", out var graph))
            {
                Flatten(graph, nodes);
            }
        }
    }

    private static bool IsArticle(JsonElement node) => Types(node).Any(ArticleTypes.Contains);

    private static bool TypeIs(JsonElement node, string type) =>
        Types(node).Any(t => string.Equals(t, type, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> Types(JsonElement node)
    {
        if (!node.TryGetProperty("@type", out var type))
        {
            yield break;
        }

        if (type.ValueKind == JsonValueKind.String)
        {
            yield return type.GetString()!;
        }
        else if (type.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in type.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    yield return item.GetString()!;
                }
            }
        }
    }

    // Follows a property path, taking the first element of any array on the way, and returns the
    // value when it ends on a string or number.
    private static string? StringAt(JsonElement? node, params string[] path)
    {
        if (node is not { } current)
        {
            return null;
        }

        foreach (var name in path)
        {
            if (current.ValueKind == JsonValueKind.Array)
            {
                current = current.EnumerateArray().FirstOrDefault();
            }

            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(name, out current))
            {
                return null;
            }
        }

        if (current.ValueKind == JsonValueKind.Array)
        {
            current = current.EnumerateArray().FirstOrDefault();
        }

        return current.ValueKind switch
        {
            JsonValueKind.String => current.GetString(),
            JsonValueKind.Number => current.GetRawText(),
            _ => null,
        };
    }

    private static string? AuthorFromSchema(JsonElement? article)
    {
        if (article is not { } node || !node.TryGetProperty("author", out var author))
        {
            return null;
        }

        var names = new List<string>();
        void Add(JsonElement value)
        {
            var name = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Object => StringAt(value, "name"),
                _ => null,
            };
            if (!string.IsNullOrWhiteSpace(name) && !names.Contains(name!.Trim()))
            {
                names.Add(name.Trim());
            }
        }

        if (author.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in author.EnumerateArray())
            {
                Add(item);
            }
        }
        else
        {
            Add(author);
        }

        return names.Count == 0 ? null : string.Join(", ", names);
    }

    private static string? ImageFromSchema(JsonElement? article)
    {
        if (article is not { } node || !node.TryGetProperty("image", out var image))
        {
            return null;
        }

        if (image.ValueKind == JsonValueKind.Array)
        {
            image = image.EnumerateArray().FirstOrDefault();
        }

        return image.ValueKind switch
        {
            JsonValueKind.String => image.GetString(),
            JsonValueKind.Object => StringAt(image, "url") ?? StringAt(image, "contentUrl"),
            _ => null,
        };
    }

    private static string? First(params string?[] values)
    {
        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var trimmed = value!.Trim();
            // Unrendered template placeholders such as "{{title}}" are not values.
            if (trimmed.StartsWith("{{", StringComparison.Ordinal) || trimmed.StartsWith("${", StringComparison.Ordinal))
            {
                continue;
            }

            return trimmed;
        }

        return null;
    }

    private static string? NotUrl(string? value) =>
        value is not null && (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                              value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            ? null
            : value;

    private static string? ShortText(IElement? element)
    {
        if (element is null)
        {
            return null;
        }

        var text = DomUtil.CollapseWhitespace(element.TextContent);
        return text.Length is > 0 and <= 80 ? text : null;
    }

    private static string DomainLabel(string host)
    {
        var parts = host.ToLowerInvariant().Split('.');
        // example.co.uk -> example; en.wikipedia.org -> wikipedia
        if (parts.Length >= 3 && parts[parts.Length - 2].Length <= 3 && parts[parts.Length - 1].Length == 2)
        {
            return parts[parts.Length - 3];
        }

        return parts.Length >= 2 ? parts[parts.Length - 2] : parts[0];
    }

    private static bool IsBrand(string title, string? siteName, string? domainLabel)
    {
        var text = Comparable(title);
        return text.Length > 0 &&
               ((siteName is not null && text == Comparable(siteName)) ||
                (domainLabel is not null && text == Comparable(domainLabel)));
    }

    private static string Comparable(string text) =>
        new string(text.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    // The <time> nearest after the article's <h1>, rather than the first in the document, which
    // can belong to a sidebar of other posts.
    private static string? TimeNearHeading(IDocument document)
    {
        var h1 = document.QuerySelector("article h1, main h1, h1");
        var times = document.QuerySelectorAll("time[datetime]").ToList();
        if (times.Count == 0)
        {
            return null;
        }

        if (h1 is not null)
        {
            var scope = h1.Closest("article, main, [role=main]") ?? h1.ParentElement;
            var near = times.FirstOrDefault(t => scope is not null && scope.Contains(t) &&
                                                 (h1.CompareDocumentPosition(t) & DocumentPositions.Following) != 0);
            if (near is not null)
            {
                return near.GetAttribute("datetime");
            }
        }

        return times[0].GetAttribute("datetime");
    }

    private static readonly System.Text.RegularExpressions.Regex DateInText = new(
        @"\b(?:\d{1,2}(?:st|nd|rd|th)?\s+(?:jan|feb|mar|apr|may|jun|jul|aug|sep|sept|oct|nov|dec)[a-z]*\.?,?\s+\d{4}" +
        @"|(?:jan|feb|mar|apr|may|jun|jul|aug|sep|sept|oct|nov|dec)[a-z]*\.?\s+\d{1,2}(?:st|nd|rd|th)?,?\s+\d{4}" +
        @"|\d{4}-\d{2}-\d{2})\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // A date written as text in a short line within a few elements of the <h1>, before or after.
    private static string? DateTextNearHeading(IDocument document)
    {
        foreach (var line in LinesNearHeading(document))
        {
            var match = DateInText.Match(line);
            if (match.Success &&
                DateTimeOffset.TryParse(System.Text.RegularExpressions.Regex.Replace(match.Value, @"(\d)(st|nd|rd|th)", "$1"),
                    CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            {
                return date.ToString("yyyy-MM-dd'T'HH:mm:ss'+00:00'", CultureInfo.InvariantCulture);
            }
        }

        return null;
    }

    // "By Jane Smith" in a short line near the <h1>.
    private static string? BylineNearHeading(IDocument document)
    {
        foreach (var line in LinesNearHeading(document))
        {
            var match = System.Text.RegularExpressions.Regex.Match(line, @"^\s*(?:written\s+)?by\s+(.+?)\s*(?:[|\u00b7\u2022]|\bon\b\s+\w+\s+\d|$)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success && DomUtil.CountWords(match.Groups[1].Value) <= 16)
            {
                var name = DateInText.Replace(match.Groups[1].Value, "").Trim().TrimEnd(',', '-', '\u2014', '\u2013').Trim();
                if (name.Length > 0)
                {
                    return name;
                }
            }
        }

        return null;
    }

    // The text of short elements just before and after the article's <h1>: up to three siblings
    // each way, at the heading's level and its parent's.
    private static IEnumerable<string> LinesNearHeading(IDocument document)
    {
        var h1 = document.QuerySelector("article h1, main h1, h1");
        if (h1 is null)
        {
            yield break;
        }

        foreach (var anchor in new[] { h1, h1.ParentElement })
        {
            if (anchor is null || anchor.LocalName is "body" or "main" or "article")
            {
                continue;
            }

            var after = anchor.NextElementSibling;
            var before = anchor.PreviousElementSibling;
            for (var i = 0; i < 3; i++)
            {
                foreach (var element in new[] { after, before })
                {
                    if (element is null)
                    {
                        continue;
                    }

                    var text = DomUtil.CollapseWhitespace(element.TextContent);
                    if (text.Length > 0 && DomUtil.CountWords(text) <= 30)
                    {
                        yield return text;
                    }
                }

                after = after?.NextElementSibling;
                before = before?.PreviousElementSibling;
            }
        }
    }

    private static string? CleanAuthor(string? author)
    {
        if (author is null)
        {
            return null;
        }

        author = DomUtil.CollapseWhitespace(author);
        // "Dr Jane Smith - https://blog.example.com/": the name, not the link.
        author = System.Text.RegularExpressions.Regex.Replace(author, @"\s*[-\u2013\u2014|,]?\s*https?://\S+", "").Trim();
        foreach (var prefix in new[] { "written by ", "posted by ", "by " })
        {
            if (author.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                author = author.Substring(prefix.Length).Trim();
                break;
            }
        }

        return author.Length == 0 ? null : author;
    }

    // "Article Title | Site Name" becomes "Article Title". The site part is recognized by matching
    // the site name, or, failing that, by being much shorter than the rest.
    internal static string CleanTitle(string title, string? siteName, bool trimShortSuffix) =>
        CleanTitle(title, siteName, trimShortSuffix, null, null);

    internal static string CleanTitle(string title, string? siteName, bool trimShortSuffix, string? domainLabel, string? h1)
    {
        foreach (var separator in TitleSeparators)
        {
            var index = title.LastIndexOf(separator, StringComparison.Ordinal);
            if (index <= 0)
            {
                continue;
            }

            var before = title.Substring(0, index).Trim();
            var after = title.Substring(index + separator.Length).Trim();

            if (siteName is not null)
            {
                if (string.Equals(after, siteName, StringComparison.OrdinalIgnoreCase))
                {
                    return before;
                }

                var first = title.IndexOf(separator, StringComparison.Ordinal);
                var head = title.Substring(0, first).Trim();
                if (string.Equals(head, siteName, StringComparison.OrdinalIgnoreCase))
                {
                    return title.Substring(first + separator.Length).Trim();
                }
            }

            // A short trailing part naming the site's domain ("- Wikipedia", "| Figma Blog") is the
            // site, even on a headline.
            var afterWords = DomUtil.CountWords(after);
            if (afterWords <= 3 && domainLabel is not null &&
                Comparable(after).StartsWith(Comparable(domainLabel), StringComparison.Ordinal))
            {
                return before;
            }

            // Without a known site name, only trim a short trailing part off a longer title.
            if (trimShortSuffix && afterWords <= 3 && DomUtil.CountWords(before) >= 3)
            {
                return before;
            }
        }

        return title;
    }

    private static DateTimeOffset? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out var date)
            ? date
            : null;
    }

    private static string? NormalizeLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return null;
        }

        // og:locale uses "en_US"; BCP 47 uses "en-US".
        return language!.Trim().Replace('_', '-');
    }

    internal static Uri? AbsoluteUri(string? value, Uri? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        value = value!.Trim();
        if (Uri.TryCreate(value, UriKind.Absolute, out var absolute) &&
            (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
        {
            return absolute;
        }

        if (baseUrl is not null && Uri.TryCreate(baseUrl, value, out var resolved))
        {
            return resolved;
        }

        return null;
    }

    private static string? AbsoluteString(string? value, Uri? baseUrl) =>
        value is null ? null : AbsoluteUri(value, baseUrl)?.AbsoluteUri ?? value;
}
