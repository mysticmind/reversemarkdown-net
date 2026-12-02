using System;
using System.Collections.Generic;
using System.Linq;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using ReverseMarkdown.Preprocessing;

namespace ReverseMarkdown.Readability.Internal;

// The extraction pipeline: find the content container first, then clean inside it with separate
// passes that can each be switched off. When too little text survives, the pipeline is re-run with
// gentler settings and the result is kept only if it recovers substantially more text.
internal static class MainContentExtractor
{
    private const int ShortContentWords = 200;
    private const int TinyContentWords = 50;

    private static readonly HashSet<string> AllowedAttributes = new(StringComparer.Ordinal)
    {
        "href", "src", "srcset", "alt", "title", "colspan", "rowspan", "headers", "scope", "lang",
        "dir", "datetime", "id", "start", "type", "cite", "open", "data-lang", "width", "height",
        "role",
    };

    private sealed record Settings(bool Hidden, bool Exact, bool Partial, bool LowScore);

    private sealed class Run
    {
        public IElement Content = null!;
        public ExtractionSource Source;
        public int Words;
        public List<Removal>? Removals;
    }

    public static MainContent Extract(Converter converter, string html, ExtractOptions options)
    {
        var parser = new HtmlParser();
        var metadata = MetadataExtractor.Extract(parser.ParseDocument(html), options.BaseUrl);

        var settings = new Settings(
            options.RemoveHiddenElements,
            options.RemoveExactSelectors,
            options.RemovePartialSelectors,
            options.RemoveLowScoring);

        var attempts = new List<(string Description, int Words)>();
        var best = Execute(parser, html, options, settings, metadata);
        var bestIndex = 0;
        attempts.Add(("default", best.Words));

        void Retry(string description, Settings relaxed, double factor)
        {
            var run = Execute(parser, html, options, relaxed, metadata);
            attempts.Add((description, run.Words));
            if (run.Words > best.Words * factor)
            {
                best = run;
                bestIndex = attempts.Count - 1;
            }
        }

        if (best.Words < ShortContentWords && settings.Partial)
        {
            Retry("without partial selectors", settings with { Partial = false }, 2);
        }

        if (best.Words < TinyContentWords && settings.Hidden)
        {
            Retry("without hidden-element removal", settings with { Hidden = false }, 2);
        }

        if (best.Words < TinyContentWords && (settings.Partial || settings.LowScore))
        {
            // Index and listing pages are mostly links and short blurbs, which the clutter passes
            // remove. Keep them when that is all the page has.
            Retry("without partial and low-score removal", settings with { Partial = false, LowScore = false }, 2);
        }

        var contentHtml = best.Content.InnerHtml.Trim();
        // Extraction is for reading, so links and emphasis are always written as Markdown, even in
        // the CommonMark-based flavors that keep inline tags as raw HTML by default.
        var document = converter.Parse(contentHtml, new ParseOptions { MarkdownInline = true });
        AddFrontMatter(document, metadata);

        return new MainContent
        {
            Html = contentHtml,
            Document = document,
            Markdown = converter.Render(document),
            Text = DomUtil.Text(best.Content),
            WordCount = best.Words,
            Source = best.Source,
            Title = metadata.Title,
            Author = metadata.Author,
            Description = metadata.Description,
            SiteName = metadata.SiteName,
            Published = metadata.Published,
            PublishedDate = metadata.PublishedDate,
            Language = metadata.Language,
            Image = metadata.Image,
            Favicon = metadata.Favicon,
            Url = metadata.Url,
            Domain = metadata.Domain,
            SchemaOrg = metadata.SchemaOrg,
            MetaTags = metadata.MetaTags,
            Diagnostics = options.Diagnostics
                ? new ExtractionDiagnostics
                {
                    ContentElement = DomUtil.Path(best.Content),
                    Attempts = attempts
                        .Select((a, i) => new ExtractionAttempt(a.Description, a.Words, i == bestIndex))
                        .ToList(),
                    Removals = best.Removals ?? [],
                }
                : null,
        };
    }

    // Flavors that write front matter (MultiMarkdown, Pandoc) pick these up; the others ignore them.
    private static void AddFrontMatter(ReverseMarkdown.Dom.MarkdownDocument document, PageMetadata metadata)
    {
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                document.Meta.Metadata.Add(new(key, value!));
            }
        }

        Add("title", metadata.Title);
        Add("author", metadata.Author);
        Add("date", metadata.Published);
        Add("description", metadata.Description);
    }

    private static Run Execute(HtmlParser parser, string html, ExtractOptions options, Settings settings, PageMetadata metadata)
    {
        var document = parser.ParseDocument(html);
        var body = document.Body ?? document.DocumentElement!;
        var run = new Run { Removals = options.Diagnostics ? new List<Removal>() : null };
        var keep = options.KeepSelectors
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .SelectMany(s => body.QuerySelectorAll(s))
            .ToList();

        // Before anything is removed: MathJax keeps its TeX in scripts, KaTeX hides its MathML.
        MathStandardizer.Apply(document);
        FootnoteStandardizer.Apply(document);
        CodeStandardizer.Apply(document);

        foreach (var element in document.QuerySelectorAll(Patterns.AlwaysRemove).ToList())
        {
            if (!IsKept(element, keep))
            {
                element.Remove();
            }
        }

        RemoveComments(body);

        if (settings.Hidden)
        {
            foreach (var element in body.QuerySelectorAll("*").ToList())
            {
                if (body.Contains(element) && IsHidden(element) && !IsKept(element, keep) &&
                    element.QuerySelector("math, .katex, .MathJax, mjx-container") is null)
                {
                    Remove(run, element, "hidden", "hidden element");
                }
            }
        }

        (run.Content, run.Source) = FindContent(body, options);

        // On a listing page the cards are the content, so they are restructured before cleaning
        // judges them; on an article, trailing card grids are left for cleaning to remove first.
        var listing = IsListing(run.Content);
        if (listing)
        {
            RestructureCardLinks(run.Content);
        }

        Clean(run, run.Content, options, settings, metadata, keep);
        if (!listing)
        {
            RestructureCardLinks(run.Content);
        }
        Normalize(run.Content, options, metadata.BaseUrl);
        run.Words = DomUtil.CountWords(DomUtil.Text(run.Content));
        return run;
    }

    private static bool IsHidden(IElement element)
    {
        if (element.HasAttribute("hidden") ||
            string.Equals(element.GetAttribute("aria-hidden"), "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (InlineStyle.IsHidden(element))
        {
            return true;
        }

        var opacity = InlineStyle.Get(element, "opacity")?.Trim();
        return opacity is "0" or "0.0";
    }

    private static void RemoveComments(INode root)
    {
        var comments = new List<INode>();
        void Collect(INode node)
        {
            foreach (var child in node.ChildNodes)
            {
                if (child.NodeType == NodeType.Comment)
                {
                    comments.Add(child);
                }
                else
                {
                    Collect(child);
                }
            }
        }

        Collect(root);
        foreach (var comment in comments)
        {
            comment.Parent?.RemoveChild(comment);
        }
    }

    // ---------------------------------------------------------------- choosing the content

    private static (IElement, ExtractionSource) FindContent(IElement body, ExtractOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.ContentSelector) &&
            body.QuerySelector(options.ContentSelector!) is { } selected)
        {
            return (selected, ExtractionSource.ContentSelector);
        }

        var candidate = FindCandidate(body);
        if (candidate is not null)
        {
            return (candidate, ExtractionSource.Candidate);
        }

        var scored = FindByParagraphScoring(body);
        if (scored is not null)
        {
            return (WidenToSiblingProse(scored, body), ExtractionSource.Scoring);
        }

        return (body, ExtractionSource.Body);
    }

    private sealed record Candidate(IElement Element, int Priority, int Words, double Score);

    // Scores every match of the known content containers, with a bonus for selectors earlier in
    // the list, and picks the best. Two corrections follow: a single more specific container nested
    // inside the winner is preferred over it (an .entry-content inside an article), and when the
    // winner is one of several sibling matches (a listing page of article cards) their common
    // parent is used instead.
    private static IElement? FindCandidate(IElement body)
    {
        var seen = new HashSet<IElement>();
        var candidates = new List<Candidate>();
        for (var i = 0; i < Patterns.ContentContainers.Length; i++)
        {
            foreach (var element in body.QuerySelectorAll(Patterns.ContentContainers[i]))
            {
                if (!seen.Add(element))
                {
                    continue;
                }

                var words = DomUtil.CountWords(element);
                if (words < 25)
                {
                    continue;
                }

                var priorityBonus = (Patterns.ContentContainers.Length - i) * 10;
                candidates.Add(new Candidate(element, i, words, ScoreElement(element) + priorityBonus));
            }
        }

        // Containers named for an article's body by their parts ("js-article-content",
        // "article-text"), ranked just above <article>, so the nested-candidate rule below picks
        // them inside a broader <main> or <article>.
        var namedPriority = Array.IndexOf(Patterns.ContentContainers, "article") - 1;
        foreach (var element in body.QuerySelectorAll("div, section, article, main"))
        {
            if (seen.Contains(element) || !DomUtil.HasArticleBodyName(element))
            {
                continue;
            }

            var words = DomUtil.CountWords(element);
            if (words < 25)
            {
                continue;
            }

            seen.Add(element);
            candidates.Add(new Candidate(element, namedPriority, words,
                ScoreElement(element) + (Patterns.ContentContainers.Length - namedPriority) * 10));
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var top = candidates.OrderByDescending(c => c.Score).First();

        var nested = candidates
            .Where(c => c.Priority < top.Priority && c.Element != top.Element &&
                        top.Element.Contains(c.Element) && c.Words > 50)
            .ToList();
        // Most specific first; a candidate is taken only when it is the single match at its level
        // and narrowing to it would not leave real prose behind (an abstract beside the body).
        foreach (var level in nested.Select(c => c.Priority).Distinct().OrderBy(p => p))
        {
            var matches = nested.Where(c => c.Priority == level).ToList();
            if (matches.Count == 1 && ProseOutside(top.Element, matches[0].Element) <= matches[0].Words * 0.3)
            {
                top = matches[0];
                break;
            }
        }

        // Count siblings matching the same selector directly, including ones too short to be
        // candidates themselves: listing cards are often individually short.
        if (top.Element.ParentElement is { } parent && parent != body.ParentElement)
        {
            var siblings = top.Priority == namedPriority
                ? parent.Children.Where(DomUtil.HasArticleBodyName).ToList()
                : parent.Children.Where(c => c.Matches(Patterns.ContentContainers[top.Priority])).ToList();
            if (siblings.Count >= 3 && top.Words < siblings.Sum(DomUtil.CountWords) * 0.4)
            {
                return parent;
            }
        }

        // Matches under 25 words were never candidates, so a short article still wins here.
        return top.Element;
    }

    // Page builders (Elementor, Divi) split one article across sibling sections, and paragraph
    // scoring finds only the best of them. Widen to each ancestor that adds real prose, at least
    // 30% more, without becoming link-heavy. Plain wrappers add nothing and are passed through.
    private static IElement WidenToSiblingProse(IElement chosen, IElement body)
    {
        var best = chosen;
        for (var ancestor = chosen.ParentElement; ancestor is not null && ancestor != body; ancestor = ancestor.ParentElement)
        {
            var added = ProseOutside(ancestor, best);
            if (added >= DomUtil.CountWords(best) * 0.3 && DomUtil.LinkDensity(ancestor) < 0.35)
            {
                best = ancestor;
            }
        }

        return best;
    }

    // Words of prose inside outer but outside inner: paragraphs and quotes with few links, not in a
    // block named as clutter.
    private static int ProseOutside(IElement outer, IElement inner)
    {
        var words = 0;
        foreach (var block in outer.QuerySelectorAll("p, blockquote, li"))
        {
            if (inner.Contains(block) || block.QuerySelector("p, blockquote, li") is not null ||
                DomUtil.LinkDensity(block) >= 0.3)
            {
                continue;
            }

            var clutter = false;
            for (var ancestor = block; ancestor is not null && ancestor != outer; ancestor = ancestor.ParentElement)
            {
                if (DomUtil.FindClutterName(ancestor) is not null || ancestor.LocalName is "nav" or "aside" or "footer" or "form")
                {
                    clutter = true;
                    break;
                }
            }

            if (!clutter)
            {
                words += DomUtil.CountWords(block);
            }
        }

        return words;
    }

    // Prose-weighted: words, paragraphs and commas count for an element, links count against it.
    private static double ScoreElement(IElement element)
    {
        var text = element.TextContent;
        var score = DomUtil.CountWords(text)
                    + 10 * element.QuerySelectorAll("p").Length
                    + DomUtil.CountChar(text, ',');
        score = (int)(score * (1 - Math.Min(DomUtil.LinkDensity(element), 0.5)));
        if (DomUtil.HasContentName(element))
        {
            score += 25;
        }

        if (DomUtil.FindClutterName(element) is not null)
        {
            score -= 25;
        }

        return score;
    }

    // For pages with no recognizable container: every paragraph-like block with real text gives
    // points to its parent (in full) and grandparent (in half), and the element with the most
    // points, discounted by its link density, wins.
    private static IElement? FindByParagraphScoring(IElement body)
    {
        var scores = new Dictionary<IElement, double>();
        foreach (var block in body.QuerySelectorAll("p, pre, td, blockquote"))
        {
            var text = DomUtil.CollapseWhitespace(block.TextContent);
            if (text.Length < 25)
            {
                continue;
            }

            var points = 1 + DomUtil.CountChar(text, ',') + Math.Min(text.Length / 100.0, 3);
            if (block.ParentElement is { } parent)
            {
                scores[parent] = scores.TryGetValue(parent, out var p) ? p + points : points;
                if (parent.ParentElement is { } grandparent)
                {
                    scores[grandparent] = scores.TryGetValue(grandparent, out var g) ? g + points / 2 : points / 2;
                }
            }
        }

        IElement? best = null;
        var bestScore = 0.0;
        foreach (var (element, score) in scores)
        {
            var adjusted = score * (1 - DomUtil.LinkDensity(element));
            if (DomUtil.HasContentName(element))
            {
                adjusted *= 1.25;
            }

            if (DomUtil.FindClutterName(element) is not null)
            {
                adjusted *= 0.5;
            }

            if (adjusted > bestScore)
            {
                best = element;
                bestScore = adjusted;
            }
        }

        return bestScore >= 5 ? best : null;
    }

    // ---------------------------------------------------------------- cleaning the content

    private static void Clean(Run run, IElement content, ExtractOptions options, Settings settings,
        PageMetadata metadata, List<IElement> keep)
    {
        foreach (var selector in options.RemoveSelectors.Where(s => !string.IsNullOrWhiteSpace(s)))
        {
            foreach (var element in content.QuerySelectorAll(selector).ToList())
            {
                if (content.Contains(element) && !IsKept(element, keep))
                {
                    Remove(run, element, "user", selector);
                }
            }
        }

        if (settings.Exact)
        {
            foreach (var selector in Patterns.ExactSelectors.Append("footer"))
            {
                foreach (var element in content.QuerySelectorAll(selector).ToList())
                {
                    if (content.Contains(element) && !IsProtected(element, keep))
                    {
                        Remove(run, element, "exact", selector);
                    }
                }
            }

            // A header holding navigation is site chrome; an article header (title, byline) stays.
            foreach (var header in content.QuerySelectorAll("header").ToList())
            {
                if (content.Contains(header) && !IsProtected(header, keep) &&
                    (header.QuerySelector("nav, [role=navigation]") is not null || header.ParentElement == content.Owner?.Body))
                {
                    Remove(run, header, "exact", "site header");
                }
            }
        }

        if (settings.Partial)
        {
            foreach (var element in content.QuerySelectorAll("*").ToList())
            {
                if (!content.Contains(element) || !DomUtil.IsBlock(element) ||
                    element.LocalName is "h1" or "h2" or "h3" or "h4" or "h5" or "h6" ||
                    IsProtected(element, keep))
                {
                    continue;
                }

                var name = DomUtil.FindClutterName(element);
                if (name is not null && !LooksLikeContent(element))
                {
                    Remove(run, element, "partial", name);
                }
            }
        }

        if (settings.LowScore)
        {
            foreach (var element in content.QuerySelectorAll(Patterns.ScoredBlocks).ToList())
            {
                if (!content.Contains(element) || IsProtected(element, keep) ||
                    element.QuerySelector("pre, table, figure, picture, video, math") is not null)
                {
                    continue;
                }

                var score = ScoreBlock(element);
                if (score < 0)
                {
                    Remove(run, element, "low-score", $"score {score}");
                }
            }
        }

        if (options.RemoveTitleHeading && metadata.Title is not null)
        {
            RemoveTitleHeading(run, content, metadata.Title);
        }

        if (settings.LowScore)
        {
            RemoveLeadingDateLines(run, content);
            RemoveLeadingBylineBlocks(run, content);
        }

        if (options.RemoveImages)
        {
            foreach (var element in content.QuerySelectorAll("img, picture, svg").ToList())
            {
                if (content.Contains(element))
                {
                    Remove(run, element, "images", element.LocalName);
                }
            }
        }
    }

    // Text that reads as prose: enough words, sentence punctuation and few links.
    private static bool LooksLikeContent(IElement element)
    {
        var text = DomUtil.CollapseWhitespace(element.TextContent);
        var words = DomUtil.CountWords(text);
        var linkDensity = DomUtil.LinkDensity(element);

        if (words > 100 && linkDensity < 0.5)
        {
            return true;
        }

        if (words > 30 && linkDensity < 0.3 && element.QuerySelector("p") is not null)
        {
            return true;
        }

        return words >= 10 && linkDensity < 0.1 && text.IndexOfAny(['.', '!', '?', '。']) >= 0;
    }

    // Below zero means navigation or boilerplate: link lists, "subscribe" boxes, copyright lines.
    private static int ScoreBlock(IElement element)
    {
        var text = DomUtil.CollapseWhitespace(element.TextContent);
        var words = DomUtil.CountWords(text);
        // A short sentence can still be boilerplate ("Sign up for our newsletter."), so only longer
        // blocks are exempt for reading like prose.
        if (words < 3 || (words >= 40 && LooksLikeContent(element)))
        {
            return 0;
        }

        var score = DomUtil.CountChar(text, ',');

        var lower = text.ToLowerInvariant();
        var hits = Patterns.BoilerplatePhrases.Count(phrase => lower.Contains(phrase, StringComparison.Ordinal));
        var calls = Patterns.CallToActionPhrases.Count(phrase => lower.Contains(phrase, StringComparison.Ordinal));

        // A call to action always counts. Topic words ("advertisements", "terms of service") are
        // something real prose can be about, so in a sentence-like block they only count when
        // dense: one per 8 words.
        var sentenceLike = words >= 10 && DomUtil.LinkDensity(element) < 0.1 && text.IndexOfAny(['.', '!', '?']) >= 0;
        score -= 10 * calls;
        if (!sentenceLike || hits * 8 >= words)
        {
            score -= 10 * hits;
        }

        var links = element.QuerySelectorAll("a").Length;
        if (links > 1 && words < 80 && DomUtil.LinkDensity(element) > 0.8)
        {
            score -= 15;
        }

        // A clutter-like class name only counts against blocks that do not read as prose: real
        // paragraphs sometimes sit in wrappers named after a neighbouring ad ("with-ad").
        if (DomUtil.FindClutterName(element) is not null && !LooksLikeContent(element))
        {
            score -= 8;
        }

        return score;
    }

    private static void RemoveTitleHeading(Run run, IElement content, string title)
    {
        var heading = content.QuerySelector("h1, h2");
        if (heading is null)
        {
            return;
        }

        // Only a heading at the very start of the content repeats the title; one further down is a
        // section heading that happens to match.
        var textBefore = DomUtil.CountWords(TextBefore(content, heading));
        if (textBefore > 30)
        {
            return;
        }

        var headingText = Comparable(heading.TextContent);
        var titleText = Comparable(title);
        if (headingText.Length > 0 &&
            (headingText == titleText ||
             (titleText.StartsWith(headingText, StringComparison.Ordinal) && headingText.Length >= titleText.Length * 0.6) ||
             (headingText.StartsWith(titleText, StringComparison.Ordinal) && titleText.Length >= headingText.Length * 0.6)))
        {
            Remove(run, heading, "title", "repeats the page title");
        }
    }

    private static readonly System.Text.RegularExpressions.Regex DateOnly = new(
        @"^(?:(?:mon|tue|wed|thu|fri|sat|sun)[a-z]*,?\s+)?(?:" +
        @"\d{1,2}(?:st|nd|rd|th)?\s+[a-z]{3,9}\.?,?\s+\d{4}" + // 2 May 2026
        @"|[a-z]{3,9}\.?\s+\d{1,2}(?:st|nd|rd|th)?,?\s+\d{4}" + // May 2, 2026
        @"|\d{4}-\d{2}-\d{2}" + // 2026-05-02
        @"|\d{1,2}[/.]\d{1,2}[/.]\d{2,4})" + // 02/05/2026
        @"(?:\s+(?:at\s+)?\d{1,2}[:.]\d{2}(?:\s*[ap]\.?m\.?)?(?:\s+[a-z]{2,5})?)?$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // A line holding nothing but a date, before the first real paragraph, is a dateline. The date
    // is already in Published, so it is dropped from the content.
    private static void RemoveLeadingDateLines(Run run, IElement content)
    {
        foreach (var element in content.QuerySelectorAll("p, div, span, time").ToList())
        {
            if (!content.Contains(element))
            {
                continue;
            }

            var text = DomUtil.CollapseWhitespace(element.TextContent);
            if (DomUtil.CountWords(text) >= 7 && text.IndexOfAny(['.', '!', '?']) >= 0)
            {
                return; // reached the first real paragraph
            }

            if (DateOnly.IsMatch(text))
            {
                Remove(run, element, "dateline", "date-only line before the content");
            }
        }
    }

    private const string AuthorMarkup = "[rel=author], address, [itemprop=author], .byline, .author, .authors, .author-list";

    // Front matter before the article: a block carrying author markup (name, photo, bio, date)
    // ahead of the first real paragraph. Author and date are already returned as metadata.
    private static void RemoveLeadingBylineBlocks(Run run, IElement content)
    {
        var firstProse = content.QuerySelectorAll("p").FirstOrDefault(p =>
        {
            var text = DomUtil.CollapseWhitespace(p.TextContent);
            return DomUtil.CountWords(text) >= 15 && text.IndexOfAny(['.', '!', '?', '\u3002']) >= 0 &&
                   DomUtil.LinkDensity(p) < 0.3 && p.Closest(AuthorMarkup) is null;
        });
        if (firstProse is null)
        {
            return;
        }

        for (var current = firstProse; current is not null && current != content; current = current.ParentElement)
        {
            for (var sibling = current.PreviousElementSibling; sibling is not null;)
            {
                var previous = sibling.PreviousElementSibling;
                if (sibling.LocalName is not ("h1" or "h2" or "h3" or "h4" or "h5" or "h6") &&
                    (sibling.Matches(AuthorMarkup) || sibling.QuerySelector(AuthorMarkup) is not null) &&
                    DomUtil.CountWords(sibling) < 120 &&
                    sibling.QuerySelector("h1, h2, h3, h4, h5, h6, pre, table, figure") is null)
                {
                    Remove(run, sibling, "byline", "author block before the article");
                }

                sibling = previous;
            }
        }
    }

    private static string TextBefore(IElement content, IElement target)
    {
        var builder = new System.Text.StringBuilder();
        var done = false;
        void Walk(INode node)
        {
            foreach (var child in node.ChildNodes)
            {
                if (done)
                {
                    return;
                }

                if (child == target)
                {
                    done = true;
                    return;
                }

                if (child.NodeType == NodeType.Text)
                {
                    builder.Append(child.TextContent).Append(' ');
                }
                else
                {
                    Walk(child);
                }
            }
        }

        Walk(content);
        return builder.ToString();
    }

    private static string Comparable(string text) =>
        new string(DomUtil.CollapseWhitespace(text).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static bool IsKept(IElement element, List<IElement> keep) =>
        keep.Count > 0 && keep.Any(k => k == element || k.Contains(element) || element.Contains(k));

    // Never removed by the clutter passes: kept elements, code, and footnote containers.
    private static bool IsProtected(IElement element, List<IElement> keep)
    {
        if (IsKept(element, keep) || DomUtil.IsInsideCode(element))
        {
            return true;
        }

        var role = element.GetAttribute("role");
        if (role is "doc-endnotes" or "doc-footnote" or "doc-bibliography")
        {
            return true;
        }

        return DomUtil.ClassAndIdNames(element).Any(n => n.Contains("footnote", StringComparison.Ordinal));
    }

    private static void Remove(Run run, IElement element, string step, string reason)
    {
        run.Removals?.Add(new Removal(step, reason, DomUtil.Describe(element), DomUtil.Snippet(element)));
        element.Remove();
    }

    // ---------------------------------------------------------------- normalizing what is left

    private static void Normalize(IElement content, ExtractOptions options, Uri? baseUrl)
    {
        foreach (var image in content.QuerySelectorAll("img").ToList())
        {
            PromoteLazySource(image);
        }

        foreach (var picture in content.QuerySelectorAll("picture").ToList())
        {
            // The <img> inside carries the fallback source; the <source> list is for the browser.
            foreach (var source in picture.QuerySelectorAll("source").ToList())
            {
                source.Remove();
            }
        }

        foreach (var link in content.QuerySelectorAll("a[href]").ToList())
        {
            var href = link.GetAttribute("href")!.Trim();
            if (href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            {
                DomUtil.Unwrap(link);
            }
            else if (!href.StartsWith("#", StringComparison.Ordinal) &&
                     MetadataExtractor.AbsoluteUri(href, baseUrl) is { } absolute)
            {
                link.SetAttribute("href", absolute.AbsoluteUri);
            }
        }

        foreach (var image in content.QuerySelectorAll("img[src]"))
        {
            var src = image.GetAttribute("src")!;
            if (!src.StartsWith("data:", StringComparison.OrdinalIgnoreCase) &&
                MetadataExtractor.AbsoluteUri(src, baseUrl) is { } absolute)
            {
                image.SetAttribute("src", absolute.AbsoluteUri);
            }
        }

        // <sup><a href="#fn-1">1</a></sup>: the link alone is the footnote reference, and the
        // converter writes it as [^1]. Left wrapped, it would also be written as superscript.
        foreach (var sup in content.QuerySelectorAll("sup").ToList())
        {
            if (sup.Children.Length == 1 && sup.Children[0] is { LocalName: "a" } anchor &&
                (anchor.GetAttribute("href") ?? "").StartsWith("#fn", StringComparison.OrdinalIgnoreCase) &&
                sup.TextContent.Trim() == anchor.TextContent.Trim())
            {
                DomUtil.Unwrap(sup);
            }
        }

        RemovePermalinkIcons(content, baseUrl);
        CollapseWhitespace(content);

        // Twice, because emptying a child can leave its parent empty.
        RemoveEmptyBlocks(content);
        RemoveEmptyBlocks(content);
        FlattenWrapperDivs(content);
        StripAttributes(content);
    }

    // Lazy-loading pages keep the real image in a data attribute and a placeholder in src.
    private static void PromoteLazySource(IElement image)
    {
        var src = image.GetAttribute("src");
        var placeholder = string.IsNullOrWhiteSpace(src) ||
                          src!.StartsWith("data:", StringComparison.OrdinalIgnoreCase);

        foreach (var attribute in new[] { "data-src", "data-lazy-src", "data-original", "data-url" })
        {
            var value = image.GetAttribute(attribute);
            if (!string.IsNullOrWhiteSpace(value) && placeholder)
            {
                image.SetAttribute("src", value!.Trim());
                return;
            }
        }

        if (placeholder)
        {
            var srcset = image.GetAttribute("srcset") ?? image.GetAttribute("data-srcset");
            var best = LargestFromSrcset(srcset);
            if (best is not null)
            {
                image.SetAttribute("src", best);
            }
        }
    }

    private static string? LargestFromSrcset(string? srcset)
    {
        if (string.IsNullOrWhiteSpace(srcset))
        {
            return null;
        }

        string? best = null;
        var bestSize = -1.0;
        foreach (var entry in srcset!.Split(','))
        {
            var parts = entry.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                continue;
            }

            var size = 1.0;
            if (parts.Length > 1)
            {
                var descriptor = parts[1];
                double.TryParse(descriptor.TrimEnd('w', 'x', 'W', 'X'),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out size);
            }

            if (size > bestSize)
            {
                best = parts[0];
                bestSize = size;
            }
        }

        return best;
    }

    // Layout <div>s carry no meaning, and in the CommonMark-based flavors a <div> is a raw HTML
    // block, so they are removed: a div holding only blocks is replaced by its children, and one
    // holding only inline content becomes a paragraph. Innermost first, so nesting collapses fully.
    private static void FlattenWrapperDivs(IElement content)
    {
        foreach (var div in content.QuerySelectorAll("div").Reverse().ToList())
        {
            if (div.ParentElement is null || DomUtil.IsInsideCode(div))
            {
                continue;
            }

            var hasText = div.ChildNodes.Any(n => n.NodeType == NodeType.Text && n.TextContent.Trim().Length > 0);
            var hasBlock = div.Children.Any(DomUtil.IsBlock);
            if (!hasText && hasBlock)
            {
                DomUtil.Unwrap(div);
            }
            else if (!hasBlock)
            {
                var paragraph = div.Owner!.CreateElement("p");
                while (div.FirstChild is { } child)
                {
                    paragraph.AppendChild(child);
                }

                div.Parent!.ReplaceChild(paragraph, div);
            }
            else
            {
                // Mixed text and blocks: wrap each run of inline content in a paragraph, then unwrap.
                var nodes = div.ChildNodes.ToList();
                IElement? run = null;
                foreach (var node in nodes)
                {
                    if (node is IElement element && DomUtil.IsBlock(element))
                    {
                        run = null;
                        continue;
                    }

                    if (run is null)
                    {
                        if (node.NodeType == NodeType.Text && node.TextContent.Trim().Length == 0)
                        {
                            continue;
                        }

                        run = div.Owner!.CreateElement("p");
                        div.InsertBefore(run, node);
                    }

                    run.AppendChild(node);
                }

                DomUtil.Unwrap(div);
            }
        }
    }

    private static void RemoveEmptyBlocks(IElement content)
    {
        foreach (var element in content.QuerySelectorAll("div, section, p, span, ul, ol, li, header, footer, figure, blockquote").ToList())
        {
            // A whitespace-only span is the space between two words ("see<span>&nbsp;</span>it"),
            // so an inline element counts as empty only when it has no text at all.
            var empty = element.LocalName == "span"
                ? element.TextContent.Length == 0
                : DomUtil.CollapseWhitespace(element.TextContent).Length == 0;
            if (!empty && element.LocalName == "span" && !DomUtil.IsInsideCode(element) &&
                element.Children.Length == 0 && element.TextContent.Trim().Length == 0)
            {
                if (InRunningText(element))
                {
                    // Keep the gap between words, as one plain space: whitespace runs and newlines
                    // at a line start would otherwise be written as character references.
                    element.TextContent = " ";
                }
                else
                {
                    element.Remove(); // whitespace between blocks is not content
                }

                continue;
            }

            if (content.Contains(element) && !DomUtil.IsInsideCode(element) && empty &&
                element.QuerySelector(Patterns.MediaOrStructure + ", br, hr") is null)
            {
                element.Remove();
            }
        }
    }

    // Cards (links wrapping blocks) hold at least half the content's words.
    private static bool IsListing(IElement content)
    {
        var cards = content.QuerySelectorAll("a[href]")
            .Where(a => a.Children.Any(c => DomUtil.IsBlock(c) || c.LocalName is "h1" or "h2" or "h3" or "h4" or "h5" or "h6"))
            .Sum(DomUtil.CountWords);
        return cards > 0 && cards >= DomUtil.CountWords(content) * 0.5;
    }

    // A card wrapped in one link (<a><h3>Title</h3><p>Summary</p></a>) has no Markdown form: a
    // link cannot hold blocks. The link moves onto the heading and the rest becomes plain text, as
    // a reader would see it. Done before cleaning, since a fully linked card scores as navigation.
    private static void RestructureCardLinks(IElement content)
    {
        foreach (var link in content.QuerySelectorAll("a[href]").ToList())
        {
            if (link.ParentElement is null || !link.Children.Any(c => DomUtil.IsBlock(c) || c.LocalName is "h1" or "h2" or "h3" or "h4" or "h5" or "h6"))
            {
                continue;
            }

            var heading = link.QuerySelector("h1, h2, h3, h4, h5, h6");
            if (heading is not null && heading.QuerySelector("a") is null)
            {
                var inner = link.Owner!.CreateElement("a");
                inner.SetAttribute("href", link.GetAttribute("href")!);
                while (heading.FirstChild is { } child)
                {
                    inner.AppendChild(child);
                }

                heading.AppendChild(inner);
            }

            DomUtil.Unwrap(link);
        }
    }

    // Outside <pre>, HTML renders any run of spaces, tabs and newlines as one space. Source
    // indentation left as is reaches the converter, which escapes it at a line start (&#9;).
    private static void CollapseWhitespace(IElement content)
    {
        var texts = new List<INode>();
        void Collect(INode node)
        {
            foreach (var child in node.ChildNodes)
            {
                if (child.NodeType == NodeType.Text)
                {
                    texts.Add(child);
                }
                else if (child is IElement element && element.LocalName is not ("pre" or "code" or "textarea" or "script" or "style"))
                {
                    Collect(element);
                }
            }
        }

        Collect(content);
        foreach (var text in texts)
        {
            var value = text.TextContent;
            var collapsed = WhitespaceRun.Replace(value, " ");
            if (!ReferenceEquals(value, collapsed) && collapsed != value)
            {
                text.TextContent = collapsed;
            }
        }
    }

    // Spaces, tabs and line breaks; not the non-breaking space, which is deliberate.
    private static readonly System.Text.RegularExpressions.Regex WhitespaceRun = new("[ \t\r\n\f]+");

    // Heading permalinks: a link to a place on the same page holding only an icon or a mark
    // (#, ¶, §, 🔗). They are navigation chrome inside the heading text.
    private static void RemovePermalinkIcons(IElement content, Uri? baseUrl)
    {
        foreach (var link in content.QuerySelectorAll("a[href]").ToList())
        {
            var href = link.GetAttribute("href")!;
            var samePage = href.StartsWith("#", StringComparison.Ordinal) ||
                           (baseUrl is not null && Uri.TryCreate(href, UriKind.Absolute, out var target) &&
                            target.Fragment.Length > 1 &&
                            string.Equals(target.GetLeftPart(UriPartial.Path), baseUrl.GetLeftPart(UriPartial.Path), StringComparison.OrdinalIgnoreCase)) ||
                           (link.ClassList.Any(c => c.Contains("permalink", StringComparison.OrdinalIgnoreCase) ||
                                                    c.Contains("anchor", StringComparison.OrdinalIgnoreCase)) && href.Contains('#'));
            if (!samePage || link.QuerySelector("img") is not null)
            {
                continue;
            }

            var text = link.TextContent.Trim();
            if (text.Length == 0 || text is "#" or "\u00b6" or "\u00a7" or "\ud83d\udd17" or "\u2693" or "link")
            {
                link.Remove();
            }
        }
    }

    // Whether an element sits among words: a sibling text node or inline element has text.
    private static bool InRunningText(IElement element)
    {
        var parent = element.ParentElement;
        if (parent is null)
        {
            return false;
        }

        return parent.ChildNodes.Any(n => n != element &&
            ((n.NodeType == NodeType.Text && n.TextContent.Trim().Length > 0) ||
             (n is IElement e && !DomUtil.IsBlock(e) && e.TextContent.Trim().Length > 0)));
    }

    // Keeps the markup that carries meaning (links, sources, table spans, code languages) and drops
    // styling and framework attributes, so Html is readable and conversion is not distracted.
    private static void StripAttributes(IElement content)
    {
        foreach (var element in content.QuerySelectorAll("*"))
        {
            // The converter reads code languages (language-x), footnote markers (footnotes,
            // footnote-ref) and math spans (math inline|display) from classes, so those stay.
            var className = element.GetAttribute("class") ?? "";
            var keepClass = element.LocalName is "code" or "pre" ||
                            className.Contains("footnote", StringComparison.OrdinalIgnoreCase) ||
                            (element.LocalName == "span" && className.StartsWith("math ", StringComparison.Ordinal));
            foreach (var attribute in element.Attributes.ToList())
            {
                if (AllowedAttributes.Contains(attribute.Name) || (keepClass && attribute.Name == "class"))
                {
                    continue;
                }

                element.RemoveAttribute(attribute.Name);
            }
        }
    }
}
