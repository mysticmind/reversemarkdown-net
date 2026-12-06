using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace ReverseMarkdown.Preprocessing;

// Rewrites syntax-highlighter output (Prism, highlight.js, Pygments, Rouge, Chroma, Hexo,
// react-syntax-highlighter, CodeMirror, Shiki...) into plain <pre><code class="language-x">:
// the code text line by line, without line-number gutters, toolbars, language labels or copy
// buttons. The whole widget is replaced, so its UI cannot leak into the Markdown.
internal static class CodeStandardizer
{
    private const string Marker = "data-rm-code";

    private static readonly Regex LanguageClass = new(@"(?:^|\s)(?:language|lang|highlight-source|highlight)-([a-z0-9+#_-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly HashSet<string> GutterNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "lineno", "linenos", "linenumber", "linenumbers", "line-number", "line-numbers", "lnt", "ln",
        "gutter", "rouge-gutter", "hljs-ln-numbers", "hljs-ln-n", "code-line-number", "line-numbers-rows",
        "react-syntax-highlighter-line-number", "blob-num", "linenodiv",
    };

    private static readonly HashSet<string> KnownLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "bash", "c", "c#", "c++", "clojure", "cpp", "csharp", "css", "dart", "diff", "dockerfile", "elixir",
        "erlang", "go", "graphql", "groovy", "haskell", "html", "ini", "java", "javascript", "js", "json",
        "jsx", "kotlin", "latex", "lean", "lua", "makefile", "markdown", "matlab", "nginx", "objective-c",
        "ocaml", "perl", "php", "powershell", "python", "r", "ruby", "rust", "scala", "scss", "shell", "sh",
        "sql", "swift", "terraform", "toml", "ts", "tsx", "typescript", "xml", "yaml", "yml", "zig", "zsh",
    };

    private static readonly HashSet<string> LineBlocks = new(StringComparer.Ordinal)
    {
        "div", "p", "li", "tr", "table", "tbody", "ul", "ol",
    };

    public static void Apply(IElement root)
    {
        var document = root.Owner!;
        var body = root;

        // Code blocks are usually <pre>; some generators (Writerside) use a div with a language.
        var blocks = body.QuerySelectorAll("pre")
            .Concat(body.QuerySelectorAll("div.code-block[data-lang], div.codeblock[data-lang], div[data-lang][class*=code]")
                .Where(d => d.QuerySelector("pre") is null))
            .ToList();
        foreach (var pre in blocks)
        {
            if (!body.Contains(pre) || pre.Closest("[" + Marker + "]") is not null ||
                IsGutter(pre) || pre.Ancestors<IElement>().Any(IsGutter) || IsNumberColumn(pre))
            {
                continue;
            }

            var widget = Widget(pre);
            var source = CodeSource(widget, pre);
            var language = Language(widget, pre, source);
            var text = CodeText(source);
            if (text.Trim().Length == 0)
            {
                continue;
            }

            var newPre = document.CreateElement("pre");
            newPre.SetAttribute(Marker, "");
            var code = document.CreateElement("code");
            if (language is not null)
            {
                code.SetAttribute("class", "language-" + language);
            }

            code.TextContent = text;
            newPre.AppendChild(code);
            widget.Parent!.ReplaceChild(newPre, widget);
        }

        foreach (var pre in root.QuerySelectorAll("[" + Marker + "]").ToList())
        {
            pre.RemoveAttribute(Marker);
        }
    }

    // The element to replace: the <pre>, or a wrapper around it holding only code UI (a toolbar
    // with a language label and copy button, a gutter column) and nothing a reader needs.
    private static IElement Widget(IElement pre)
    {
        // A table layout with a gutter column: the table, or the figure/div around it.
        var table = pre.Closest("table");
        if (table is not null &&
            (table.QuerySelector(".gutter, .linenos, .rouge-gutter, .lineno, td.blob-num") is not null ||
             table.QuerySelectorAll("pre").Any(IsNumberColumn)))
        {
            pre = table;
        }

        var current = pre;
        while (current.ParentElement is { } parent &&
               parent.LocalName is not ("body" or "article" or "main" or "section") &&
               // A table cell or list item is structure around the code, not part of its widget.
               (current == pre ? parent.LocalName is not ("td" or "th" or "li" or "dd") : current.LocalName is not ("td" or "th" or "tr" or "li" or "dd")))
        {
            var others = parent.Children.Where(c => c != current).ToList();
            var otherText = others.Sum(o => StandardizeDom.CollapseWhitespace(o.TextContent).Length);
            if (others.Any(o => o.LocalName is "p" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "pre" or "blockquote" ||
                                o.QuerySelector("p, h1, h2, h3, h4, h5, h6, pre, blockquote, table, img") is not null) ||
                otherText > 30 ||
                parent.ChildNodes.Any(n => n.NodeType == NodeType.Text && n.TextContent.Trim().Length > 0))
            {
                break;
            }

            current = parent;
        }

        return current;
    }

    // Where the code text lives: an editor's content element, the code cell of a gutter table, a
    // <code>, or the <pre> itself.
    private static IElement CodeSource(IElement widget, IElement pre)
    {
        var editor = widget.QuerySelector(".cm-content, .CodeMirror-code, .view-lines, .ace_text-layer");
        if (editor is not null)
        {
            return editor;
        }

        // A gutter table: the cell that is not the gutter.
        if (widget.LocalName == "table" || widget.QuerySelector("table") is { } table && table.Contains(pre))
        {
            var cell = pre.Closest("td");
            if (cell is not null && !IsGutter(cell) && !cell.Ancestors<IElement>().Any(IsGutter))
            {
                return pre;
            }
        }

        var code = pre.Children.Length == 1 && pre.Children[0].LocalName == "code" ? pre.Children[0] : null;
        return code ?? pre;
    }

    private static string? Language(IElement widget, IElement pre, IElement source)
    {
        foreach (var element in new[] { source, pre, source.QuerySelector("code"), widget, pre.ParentElement, widget.ParentElement })
        {
            if (element is null)
            {
                continue;
            }

            var attribute = element.GetAttribute("data-lang") ?? element.GetAttribute("data-language");
            if (!string.IsNullOrWhiteSpace(attribute) && !attribute!.Equals("text", StringComparison.OrdinalIgnoreCase))
            {
                return Normalize(attribute);
            }

            var match = LanguageClass.Match(element.GetAttribute("class") ?? "");
            if (match.Success && !match.Groups[1].Value.Equals("text", StringComparison.OrdinalIgnoreCase))
            {
                return Normalize(match.Groups[1].Value);
            }

            // Hexo and similar: <figure class="highlight cpp">.
            var classes = (element.GetAttribute("class") ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (classes.Length >= 2 && classes[0] == "highlight" && KnownLanguages.Contains(classes[1]))
            {
                return Normalize(classes[1]);
            }
        }

        // A toolbar label naming the language: "java", "Python".
        foreach (var label in widget.QuerySelectorAll("span, div, small, figcaption"))
        {
            if (label.Children.Length == 0 && !label.Contains(source) && KnownLanguages.Contains(label.TextContent.Trim()))
            {
                return Normalize(label.TextContent.Trim());
            }
        }

        // ChatGPT-style headers put the label in a text node next to an icon.
        foreach (var header in widget.QuerySelectorAll("div"))
        {
            if (header.Contains(source))
            {
                continue;
            }

            var text = string.Concat(header.ChildNodes.Where(n => n.NodeType == NodeType.Text).Select(n => n.TextContent)).Trim();
            if (KnownLanguages.Contains(text))
            {
                return Normalize(text);
            }
        }

        return null;
    }

    // The page's own name for the language is kept (js stays js); only names that do not work
    // as a fence info string are rewritten.
    private static string Normalize(string language) => language.Trim().ToLowerInvariant() switch
    {
        "c#" => "csharp",
        "c++" => "cpp",
        var other => other,
    };

    private static string CodeText(IElement source)
    {
        var gutters = Gutters(source);
        var builder = new StringBuilder();
        Append(source, builder, gutters);

        var lines = builder.ToString().Replace("\r\n", "\n").Replace(' ', ' ').Split('\n').ToList();
        while (lines.Count > 0 && lines[0].Trim().Length == 0)
        {
            lines.RemoveAt(0);
        }

        while (lines.Count > 0 && lines[lines.Count - 1].Trim().Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return string.Join("\n", lines.Select(l => l.TrimEnd()));
    }

    private static void Append(INode node, StringBuilder builder, HashSet<IElement> gutters)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child.NodeType == NodeType.Text)
            {
                builder.Append(child.TextContent);
                continue;
            }

            if (child is not IElement element || gutters.Contains(element) ||
                element.LocalName is "button" or "svg" or "style" or "script" or "template" ||
                (element.LocalName == "textarea" && element.ClassList.Contains("ace_text-input")))
            {
                continue;
            }

            if (element.LocalName == "br")
            {
                builder.Append('\n');
                continue;
            }

            var block = LineBlocks.Contains(element.LocalName) ||
                        (InlineStyleValue(element, "display") is "block" or "flex");
            if (block && builder.Length > 0 && builder[builder.Length - 1] != '\n')
            {
                builder.Append('\n');
            }

            Append(element, builder, gutters);

            if (block && builder.Length > 0 && builder[builder.Length - 1] != '\n' &&
                element.NextSibling is not IElement { LocalName: "br" })
            {
                builder.Append('\n');
            }
        }
    }

    // Line-number elements: by name, by "user-select: none" on a number, or by position (the first
    // element of each line holding just a number, counting up line by line).
    private static HashSet<IElement> Gutters(IElement source)
    {
        var gutters = new HashSet<IElement>();
        foreach (var element in source.QuerySelectorAll("*"))
        {
            if (IsGutter(element) ||
                (element.TextContent.Trim().All(char.IsDigit) && element.TextContent.Trim().Length > 0 &&
                 (InlineStyleValue(element, "user-select") == "none" || element.HasAttribute("data-line-number"))))
            {
                gutters.Add(element);
            }
        }

        // Positional gutters: line wrappers whose first child is a counting number.
        foreach (var container in new[] { source }.Concat(source.QuerySelectorAll("*")))
        {
            var lines = container.Children.Where(c => c.Children.Length >= 2).ToList();
            if (lines.Count < 2 || lines.Count != container.Children.Length)
            {
                continue;
            }

            var numbers = lines.Select(l => l.Children[0]).ToList();
            if (numbers.All(n => int.TryParse(n.TextContent.Trim(), out _)) &&
                numbers.Select(n => int.Parse(n.TextContent.Trim(), System.Globalization.CultureInfo.InvariantCulture))
                       .Zip(numbers.Skip(1).Select(n => int.Parse(n.TextContent.Trim(), System.Globalization.CultureInfo.InvariantCulture)), (a, b) => b - a)
                       .All(step => step == 1))
            {
                gutters.UnionWith(numbers);
            }
        }

        return gutters;
    }

    // A <pre> holding nothing but counting line numbers (1, 2, 3...) is a gutter column, whatever
    // its classes say: Chroma gives the gutter and code cells the same class.
    private static bool IsNumberColumn(IElement pre)
    {
        var lines = pre.TextContent.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (lines.Count == 0 || !lines.All(l => l.All(char.IsDigit) && l.Length <= 5))
        {
            return false;
        }

        var numbers = lines.Select(l => int.Parse(l, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        return numbers.Zip(numbers.Skip(1), (a, b) => b - a).All(step => step == 1);
    }

    private static bool IsGutter(IElement element) =>
        StandardizeDom.ClassAndIdNames(element).Any(GutterNames.Contains) ||
        element.ClassList.Any(c => c.EndsWith("line-number", StringComparison.OrdinalIgnoreCase) ||
                                   c.EndsWith("line-numbers", StringComparison.OrdinalIgnoreCase)) ||
        (element.LocalName == "td" && StandardizeDom.ClassAndIdNames(element).Any(n => n.Contains("gutter", StringComparison.Ordinal) || n.Contains("lineno", StringComparison.Ordinal)));

    private static string? InlineStyleValue(IElement element, string property) =>
        ReverseMarkdown.Preprocessing.InlineStyle.Get(element, property)?.Trim().ToLowerInvariant();
}
