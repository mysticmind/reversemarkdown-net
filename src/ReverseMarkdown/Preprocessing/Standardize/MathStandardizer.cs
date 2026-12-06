using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace ReverseMarkdown.Preprocessing;

// Rewrites every way a page renders math (KaTeX, MathJax 2 and 3, MathML, Wikipedia, Hurmet,
// LaTeX image services, data attributes) into the one shape the converter reads as math:
// <span class="math inline|display">LaTeX</span>. The whole rendered widget is replaced, so a
// formula that the page shows twice (rendered HTML plus a MathML copy) comes out once.
//
// Runs on the freshly parsed document, before scripts are removed (MathJax 2 keeps its source in
// <script type="math/tex">) and before hidden elements are (KaTeX marks its MathML aria-hidden).
internal static class MathStandardizer
{
    // Marks the spans this class creates, so they are not processed again. The attribute is not
    // on the allow list, so it is stripped from the final HTML.
    private const string Marker = "data-rm-math";

    private static readonly string[] LatexAttributes = ["data-latex", "data-math", "data-tex", "data-formula", "data-equation"];

    private static readonly Regex CodecogsUrl = new(@"latex\.codecogs\.com/[a-z]+(?:\.(?:image|latex))?\?(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex GoogleChartUrl = new(@"chart\.apis\.google\.com/chart\?(?:.*&)?cht=tx&(?:.*&)?chl=([^&]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static void Apply(IElement root)
    {
        var body = root;

        // MathJax 2: the TeX lives in a script next to the rendered output.
        foreach (var script in root.QuerySelectorAll("script[type^='math/tex' i]").ToList())
        {
            var display = (script.GetAttribute("type") ?? "").Contains("mode=display", StringComparison.OrdinalIgnoreCase);
            RemoveMathJaxRendering(script);
            Replace(script, script.TextContent, display);
        }

        // Widgets that carry their source on the outermost element, outermost first so nested
        // renderings go with their wrapper.
        // <math> is matched by tag name: it lives in the MathML namespace, which a plain type
        // selector does not reliably reach.
        var widgets = body.QuerySelectorAll(
                ".katex-display, .katex, mjx-container, .MathJax_Display, .MathJax, .mwe-math-element, " +
                ".hurmet-tex, [data-latex], [data-math], [data-tex], [data-formula], [data-equation]")
            .Concat(MathElements(body))
            .Distinct()
            .OrderBy(e => e, DocumentOrder.Instance)
            .ToList();
        foreach (var element in widgets)
        {
            if (!body.Contains(element) || element.Closest("[" + Marker + "]") is not null)
            {
                continue;
            }

            var latex = FindLatex(element);
            if (latex is null)
            {
                continue;
            }

            Replace(element, latex, IsDisplay(element));
        }

        // LaTeX rendered as an image by a web service: the formula is in the URL.
        foreach (var image in body.QuerySelectorAll("img[src]").ToList())
        {
            var latex = LatexFromImageUrl(image.GetAttribute("src")!);
            if (latex is not null)
            {
                var display = image.ParentElement is { } parent && parent.Children.Length == 1 &&
                              parent.LocalName is "p" or "div" or "center" && StandardizeDom.CollapseWhitespace(parent.TextContent).Length == 0;
                Replace(image, latex, display);
            }
        }

        foreach (var span in root.QuerySelectorAll("[" + Marker + "]").ToList())
        {
            span.RemoveAttribute(Marker);
        }
    }

    private static string? FindLatex(IElement element)
    {
        foreach (var attribute in LatexAttributes)
        {
            if (Attribute(element, attribute) is { } value)
            {
                return value;
            }
        }

        if (element.ClassList.Contains("hurmet-tex") && Attribute(element, "data-entry") is { } entry)
        {
            return entry;
        }

        // The first TeX annotation or alttext inside: KaTeX, LaTeXML, arXiv, Wikipedia, MathJax assistive MathML.
        var annotation = TexAnnotation(element);
        if (annotation is not null)
        {
            return annotation;
        }

        var math = element.LocalName == "math" ? element : MathElements(element).FirstOrDefault();
        if (math is not null)
        {
            if (Attribute(math, "alttext") is { } alt)
            {
                return alt;
            }

            var converted = MathMLToLatex.Convert(math);
            if (converted.Trim().Length > 0)
            {
                return converted;
            }
        }

        // Wikipedia's fallback image carries the TeX as its alt text.
        if (element.ClassList.Contains("mwe-math-element") &&
            element.QuerySelector("img.mwe-math-fallback-image-inline, img.mwe-math-fallback-image-display, img[alt]")?.GetAttribute("alt") is { Length: > 0 } imageAlt)
        {
            return imageAlt;
        }

        return null;
    }

    private static bool IsDisplay(IElement element)
    {
        if (element.ClassList.Contains("katex-display") || element.ClassList.Contains("MathJax_Display") ||
            element.QuerySelector(".katex-display, .mwe-math-mathml-display, .mwe-math-fallback-image-display") is not null ||
            element.Closest(".katex-display") is not null)
        {
            return true;
        }

        if (string.Equals(element.GetAttribute("display"), "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.GetAttribute("display"), "block", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var math = element.LocalName == "math" ? element : MathElements(element).FirstOrDefault();
        if (math is not null && string.Equals(math.GetAttribute("display"), "block", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return element.ClassList.Any(c => c.Contains("display", StringComparison.OrdinalIgnoreCase)) ||
               element.LocalName == "div" ||
               (element.ParentElement is { LocalName: "div" } wrapper && wrapper.ClassList.Contains("math") && wrapper.Children.Length == 1);
    }

    private static IEnumerable<IElement> MathElements(IElement root) =>
        root.GetElementsByTagName("math").Where(e => e.LocalName == "math");

    // A TeX annotation: encoding says so, or (when encoding is missing) the text looks like TeX.
    private static string? TexAnnotation(IElement element)
    {
        foreach (var annotation in element.GetElementsByTagName("annotation"))
        {
            var text = annotation.TextContent.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            var encoding = annotation.GetAttribute("encoding");
            if (encoding is null
                    ? text.IndexOfAny(['\\', '^', '_', '{']) >= 0 || text.All(c => char.IsLetterOrDigit(c) || " +-=()".IndexOf(c) >= 0)
                    : encoding.IndexOf("tex", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return text;
            }
        }

        return null;
    }

    private sealed class DocumentOrder : IComparer<IElement>
    {
        public static readonly DocumentOrder Instance = new();

        public int Compare(IElement? x, IElement? y)
        {
            if (ReferenceEquals(x, y) || x is null || y is null)
            {
                return 0;
            }

            var position = x.CompareDocumentPosition(y);
            return (position & DocumentPositions.Following) != 0 ? -1 : 1;
        }
    }

    // MathJax 2 renders into elements just before the script: a preview, then the formula.
    private static void RemoveMathJaxRendering(IElement script)
    {
        var id = script.GetAttribute("id");
        for (var previous = script.PreviousElementSibling; previous is not null;)
        {
            var next = previous.PreviousElementSibling;
            var isRendering = previous.ClassList.Any(c => c.StartsWith("MathJax", StringComparison.Ordinal)) ||
                              previous.LocalName.StartsWith("mjx-", StringComparison.Ordinal) ||
                              (id is not null && (previous.GetAttribute("id") ?? "").StartsWith(id + "-", StringComparison.Ordinal));
            if (!isRendering)
            {
                break;
            }

            previous.Remove();
            previous = next;
        }
    }

    private static string? LatexFromImageUrl(string src)
    {
        var match = CodecogsUrl.Match(src);
        if (!match.Success)
        {
            match = GoogleChartUrl.Match(src);
        }

        if (!match.Success)
        {
            return null;
        }

        var latex = Uri.UnescapeDataString(match.Groups[1].Value.Replace('+', ' ')).Trim();
        // Codecogs accepts leading rendering options such as \dpi{110} or \bg_white.
        latex = Regex.Replace(latex, @"^(?:\\(?:dpi\{\d+\}|bg_\w+|bg\{\w+\}|fn_\w+|large|small|tiny|huge|Large|LARGE|Huge|inline)\s*)+", "");
        return latex.Length == 0 ? null : latex;
    }

    private static string? Attribute(IElement element, string name)
    {
        var value = element.GetAttribute(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static void Replace(IElement element, string latex, bool display)
    {
        latex = StripDelimiters(latex.Trim());
        if (latex.Length == 0)
        {
            element.Remove();
            return;
        }

        var span = element.Owner!.CreateElement("span");
        span.SetAttribute("class", display ? "math display" : "math inline");
        span.SetAttribute(Marker, "");
        span.TextContent = latex;

        if (display)
        {
            // Display math stands on its own line, so it gets its own paragraph unless the page
            // already gave it a block of its own.
            var parent = element.ParentElement;
            var alone = parent is not null && parent.LocalName is "p" or "div" or "figure" or "td" or "li" or "center" &&
                        parent.ChildNodes.All(n => n == element || (n.NodeType == NodeType.Text && n.TextContent.Trim().Length == 0));
            if (!alone && element.Closest("p") is null)
            {
                var paragraph = element.Owner.CreateElement("p");
                paragraph.AppendChild(span);
                element.Parent!.ReplaceChild(paragraph, element);
                return;
            }
        }

        element.Parent!.ReplaceChild(span, element);
    }

    private static string StripDelimiters(string latex)
    {
        if (latex.Length >= 4 &&
            ((latex.StartsWith(@"\(", StringComparison.Ordinal) && latex.EndsWith(@"\)", StringComparison.Ordinal)) ||
             (latex.StartsWith(@"\[", StringComparison.Ordinal) && latex.EndsWith(@"\]", StringComparison.Ordinal)) ||
             (latex.StartsWith("$$", StringComparison.Ordinal) && latex.EndsWith("$$", StringComparison.Ordinal))))
        {
            return latex.Substring(2, latex.Length - 4).Trim();
        }

        if (latex.Length >= 2 && latex[0] == '$' && latex[latex.Length - 1] == '$')
        {
            return latex.Substring(1, latex.Length - 2).Trim();
        }

        return latex;
    }
}
