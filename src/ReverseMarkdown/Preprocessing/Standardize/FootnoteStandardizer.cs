using System;
using System.Collections.Generic;
using System.Linq;
using AngleSharp.Dom;

namespace ReverseMarkdown.Preprocessing;

// Rewrites footnote markup the converter does not recognize into the shape it does:
// <a href="#fn-N">N</a> references and a <section class="footnotes"> list of <li id="fn-N">.
// Runs before hidden elements are removed, because inline footnotes are usually hidden until
// clicked or hovered.
internal static class FootnoteStandardizer
{
    public static void Apply(IElement root)
    {
        var document = root.Owner!;

        // LaTeXML repeats a footnote's mark wherever it is cited again; the note itself is elsewhere.
        foreach (var mark in root.QuerySelectorAll(".ltx_note.ltx_role_footnotemark").ToList())
        {
            mark.Remove();
        }

        InlineNotes(document, root, ".ltx_note.ltx_role_footnote", ".ltx_note_mark", ".ltx_note_content", ".ltx_note_mark, .ltx_tag");
        DataDefinitionNotes(document, root);
        LinkedNotes(document, root);
        NumberedNotes(document, root);
    }

    // Numbered links to an element inside a footnotes block, in a shape the converter does not
    // know (it reads #fn... links): <a href="#footnote-1">1</a> pointing at the definition.
    private static void LinkedNotes(IDocument document, IElement root)
    {
        var body = root;
        var blocks = LabelledBlocks(body);
        if (blocks.Count == 0)
        {
            return;
        }

        // Each numbered link with its target, where the target sits in a footnotes block.
        var links = new List<(IElement Link, string Key, IElement Target, IElement Block)>();
        foreach (var link in body.QuerySelectorAll("a[href^='#']"))
        {
            var href = link.GetAttribute("href")!;
            if (href.StartsWith("#fn", StringComparison.OrdinalIgnoreCase) && href.Length > 3 && !char.IsLetter(href[3]))
            {
                continue; // already the converter's shape
            }

            var key = link.TextContent.Trim().Trim('[', ']');
            if (!IsNumber(key))
            {
                continue;
            }

            var target = document.GetElementById(Uri.UnescapeDataString(href.Substring(1)));
            // The outermost footnotes block holding the target but not the reference: the whole
            // section is consumed, and the reference stays where it is.
            var block = target is null
                ? null
                : blocks.Where(b => b.Contains(target) && !b.Contains(link)).OrderBy(b => Depth(b)).FirstOrDefault();
            if (target is not null && block is not null && !ConverterReadsIt(target))
            {
                links.Add((link, key, target, block));
            }
        }

        if (links.Count == 0)
        {
            return;
        }

        var targets = links.Select(l => l.Target).Distinct().ToList();
        var notes = new List<(string Key, string Html)>();
        IElement? container = null;

        foreach (var (link, key, target, block) in links)
        {
            if (!notes.Any(n => n.Key == key))
            {
                notes.Add((key, DefinitionHtml(Definition(target, block, targets), link, key)));
            }

            container ??= ContentAncestor(link);

            // The same note shown inline as a sidenote, right after the reference.
            var reference = link.ParentElement is { LocalName: "sup" } wrapper && wrapper.Children.Length == 1 ? wrapper : link;
            if (reference.NextElementSibling is { } next &&
                StandardizeDom.ClassAndIdNames(next).Any(n => n.Contains("sidenote", StringComparison.Ordinal) || n.Contains("marginnote", StringComparison.Ordinal)))
            {
                next.Remove();
            }

            ReplaceWithReference(document, reference, key);
        }

        foreach (var block in links.Select(l => l.Block).Distinct().ToList())
        {
            block.Remove();
        }

        AppendSection(document, container, notes, root);
    }

    // An <li id> in a footnotes section the converter already reads (class "footnotes" or
    // role="doc-endnotes"): its references are left for the converter.
    private static bool ConverterReadsIt(IElement target) =>
        target.LocalName == "li" &&
        target.Closest("[role=doc-endnotes], .footnotes") is not null;

    // The definition holding a target: the largest element around it, up to the footnotes block,
    // that does not also hold another note's target. A list item is one definition on its own.
    private static IElement Definition(IElement target, IElement block, List<IElement> targets)
    {
        var item = target;
        while (item != block && item.LocalName != "li" && item.ParentElement is { } parent && parent != block && block.Contains(parent) &&
               !targets.Any(t => t != target && parent.Contains(t)))
        {
            item = parent;
        }

        return item;
    }

    private static string DefinitionHtml(IElement item, IElement link, string key)
    {
        var copy = (IElement)item.Clone(deep: true);
        copy.RemoveAttribute("id");

        // Back-links to the reference.
        var linkId = link.GetAttribute("id");
        foreach (var back in copy.QuerySelectorAll("a[href^='#']").ToList())
        {
            var backHref = back.GetAttribute("href")!.Substring(1);
            if ((linkId is not null && backHref == linkId) || back.TextContent.Trim() is "\u21a9" or "\u21a9\ufe0e" or "^")
            {
                (back.ParentElement is { LocalName: "sup" } sup && sup.Children.Length == 1 ? sup : back).Remove();
            }
        }

        // A leading number label ("<sup>1</sup>" or "1.") repeats the key.
        if (copy.FirstElementChild is { } label && label.LocalName is "sup" or "span" or "a" &&
            label.TextContent.Trim().TrimEnd('.', ':', ')') == key &&
            copy.ChildNodes.TakeWhile(n => n != label).All(n => n.TextContent.Trim().Length == 0))
        {
            label.Remove();
        }

        return copy.InnerHtml.Trim();
    }

    // A definition copied from the page keeps the page's wrappers (<div class="footnote-body">),
    // which some flavors write as fenced divs or raw HTML inside the note. They carry nothing for
    // the note, so they are unwrapped, innermost first; math spans stay.
    private static void UnwrapDefinitionWrappers(IElement item)
    {
        foreach (var wrapper in item.QuerySelectorAll("div, span").Reverse().ToList())
        {
            if (!wrapper.ClassList.Contains("math"))
            {
                StandardizeDom.Unwrap(wrapper);
            }
        }
    }

    private static int Depth(IElement element)
    {
        var depth = 0;
        for (var parent = element.ParentElement; parent is not null; parent = parent.ParentElement)
        {
            depth++;
        }

        return depth;
    }

    // <span data-definition="id">*</span> referencing a (usually hidden) element with that id.
    private static void DataDefinitionNotes(IDocument document, IElement root)
    {
        var references = root.QuerySelectorAll("[data-definition], [data-footnote-id]").ToList();
        var notes = new List<(string Key, string Html)>();
        IElement? container = null;
        foreach (var reference in references)
        {
            var id = reference.GetAttribute("data-definition") ?? reference.GetAttribute("data-footnote-id");
            var definition = string.IsNullOrWhiteSpace(id) ? null : document.GetElementById(id!.Trim());
            if (definition is null || definition.Contains(reference))
            {
                continue;
            }

            var key = (notes.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            notes.Add((key, definition.InnerHtml.Trim()));
            container ??= ContentAncestor(reference);
            definition.Remove();
            ReplaceWithReference(document, reference, key);
        }

        AppendSection(document, container, notes, root);
    }

    // Bare numbered references (<sup>1</sup>, no link) whose notes sit elsewhere: in a block
    // labelled as footnotes (often outside the article), or in sidenote <aside>s. A <sup> only
    // counts as a reference when a note with its number exists, so x<sup>2</sup> stays math.
    private static void NumberedNotes(IDocument document, IElement root)
    {
        var body = root;
        var definitions = new Dictionary<string, string>(StringComparer.Ordinal);
        var consumed = new List<IElement>();

        foreach (var block in NoteBlocks(body))
        {
            var found = ReadNumberedNotes(block);
            if (found.Count == 0)
            {
                continue;
            }

            foreach (var (key, html) in found)
            {
                if (!definitions.ContainsKey(key))
                {
                    definitions[key] = html;
                }
            }

            consumed.Add(block);
        }

        if (definitions.Count == 0)
        {
            return;
        }

        var references = body.QuerySelectorAll("sup")
            .Where(sup => !consumed.Any(c => c.Contains(sup)) &&
                          sup.QuerySelector("a[href^='#']") is null &&
                          IsNumber(sup.TextContent.Trim()) &&
                          definitions.ContainsKey(sup.TextContent.Trim()))
            .ToList();
        if (references.Count == 0)
        {
            return;
        }

        var container = ContentAncestor(references[0]);
        var notes = new List<(string Key, string Html)>();
        foreach (var reference in references)
        {
            var key = reference.TextContent.Trim();
            if (!notes.Any(n => n.Key == key))
            {
                notes.Add((key, definitions[key]));
            }

            ReplaceWithReference(document, reference, key);
        }

        foreach (var block in consumed)
        {
            block.Remove();
        }

        AppendSection(document, container, notes, root);
    }

    // Blocks that hold notes: sidenote asides, and elements labelled as footnotes or notes by
    // their class, id or heading. Innermost labelled blocks only, so a page wrapper is not taken.
    private static IEnumerable<IElement> NoteBlocks(IElement body)
    {
        var blocks = LabelledBlocks(body);
        return blocks.Where(b => !blocks.Any(other => other != b && b.Contains(other) && other.LocalName != "ol"));
    }

    private static List<IElement> LabelledBlocks(IElement body)
    {
        var blocks = new List<IElement>();
        foreach (var element in body.QuerySelectorAll("aside, div, section, footer, ol"))
        {
            var labelled = element.LocalName == "aside" ||
                           StandardizeDom.ClassAndIdNames(element)
                               // State classes describe the page, not the block: "has-sidenotes".
                               .Where(n => !n.StartsWith("has-", StringComparison.Ordinal) && !n.StartsWith("with-", StringComparison.Ordinal) &&
                                           !n.StartsWith("is-", StringComparison.Ordinal))
                               .Any(n => n.Contains("footnote", StringComparison.Ordinal) || n.Contains("endnote", StringComparison.Ordinal) ||
                                         n.Split('-', '_').Any(part => part is "notes" or "sidenote" or "sidenotes")) ||
                           (element.LocalName != "ol" && element.Children.FirstOrDefault() is { } first &&
                            first.LocalName is "h2" or "h3" or "h4" or "h5" or "h6" &&
                            first.TextContent.Trim().TrimEnd(':') is "Footnotes" or "Notes" or "Endnotes");
            if (labelled)
            {
                blocks.Add(element);
            }
        }

        return blocks;
    }

    private static List<(string Key, string Html)> ReadNumberedNotes(IElement block)
    {
        var notes = new List<(string, string)>();

        // An ordered list: numbered by its start attribute, or by a number in each item's id.
        var list = block.LocalName == "ol" ? block : block.QuerySelector("ol");
        if (list is not null)
        {
            var start = int.TryParse(list.GetAttribute("start"), out var s) ? s : 1;
            var index = 0;
            foreach (var item in list.Children.Where(c => c.LocalName == "li"))
            {
                var idNumber = System.Text.RegularExpressions.Regex.Match(item.GetAttribute("id") ?? "", @"\d+");
                var key = idNumber.Success ? idNumber.Value : (start + index).ToString(System.Globalization.CultureInfo.InvariantCulture);
                notes.Add((key, item.InnerHtml.Trim()));
                index++;
            }

            if (notes.Count > 0)
            {
                return notes;
            }
        }

        // Paragraphs that start with <sup>N</sup>; anything after one, up to the next, continues it.
        string? currentKey = null;
        var current = new System.Text.StringBuilder();
        foreach (var child in block.Children)
        {
            if (child.LocalName is "h2" or "h3" or "h4" or "h5" or "h6")
            {
                continue;
            }

            var lead = child.LocalName == "p" ? child.FirstElementChild : null;
            var leadsWithNumber = lead is { LocalName: "sup" } && IsNumber(lead.TextContent.Trim()) &&
                                  child.ChildNodes.TakeWhile(n => n != lead).All(n => n.TextContent.Trim().Length == 0);
            if (leadsWithNumber)
            {
                Flush();
                currentKey = lead!.TextContent.Trim();
                lead.Remove();
                current.Append(child.InnerHtml.Trim());
            }
            else if (currentKey is not null && child.TextContent.Trim().Length > 0)
            {
                current.Append(child.OuterHtml);
            }
        }

        Flush();
        return notes;

        void Flush()
        {
            if (currentKey is not null && current.Length > 0)
            {
                notes.Add((currentKey, current.ToString()));
            }

            currentKey = null;
            current.Clear();
        }
    }

    private static bool IsNumber(string text) => text.Length is > 0 and <= 3 && text.All(char.IsDigit);

    private static IElement? ContentAncestor(IElement element) =>
        element.Closest("article, main, [role=main], .entry-content, .post-content") ?? element.Closest("p")?.ParentElement;

    private static void ReplaceWithReference(IDocument document, IElement element, string key)
    {
        var reference = document.CreateElement("a");
        reference.SetAttribute("href", "#fn-" + key);
        reference.TextContent = key;
        element.Parent!.ReplaceChild(reference, element);
    }

    private static void AppendSection(IDocument document, IElement? container, List<(string Key, string Html)> notes, IElement root)
    {
        if (notes.Count == 0)
        {
            return;
        }

        var section = document.CreateElement("section");
        section.SetAttribute("class", "footnotes");
        var list = document.CreateElement("ol");
        foreach (var (key, html) in notes)
        {
            var item = document.CreateElement("li");
            item.SetAttribute("id", "fn-" + key);
            item.InnerHtml = html;
            UnwrapDefinitionWrappers(item);
            list.AppendChild(item);
        }

        section.AppendChild(list);
        (container ?? root).AppendChild(section);
    }

    // LaTeXML (arXiv) writes each footnote inline: a visible mark, then the note itself hidden in
    // a sibling span. The same note can be referenced more than once with the same mark.
    private static void InlineNotes(IDocument document, IElement root, string noteSelector, string markSelector, string contentSelector, string removeFromContent)
    {
        var notes = root.QuerySelectorAll(noteSelector).ToList();
        if (notes.Count == 0)
        {
            return;
        }

        var definitions = new Dictionary<string, string>(StringComparer.Ordinal);
        var order = new List<string>();
        IElement? container = null;

        foreach (var note in notes)
        {
            if (note.ParentElement is null)
            {
                continue;
            }

            var mark = note.QuerySelector(markSelector)?.TextContent.Trim();
            var content = note.QuerySelector(contentSelector);
            if (string.IsNullOrEmpty(mark) || content is null)
            {
                continue;
            }

            foreach (var extra in content.QuerySelectorAll(removeFromContent).ToList())
            {
                extra.Remove();
            }

            var key = new string(mark!.Where(char.IsLetterOrDigit).ToArray());
            if (key.Length == 0)
            {
                continue;
            }

            if (!definitions.ContainsKey(key))
            {
                definitions[key] = content.InnerHtml.Trim();
                order.Add(key);
            }

            container ??= note.Closest("article, main, [role=main], .ltx_page_content") ?? note.Closest("p")?.ParentElement;

            var reference = document.CreateElement("a");
            reference.SetAttribute("href", "#fn-" + key);
            reference.TextContent = key;
            note.Parent!.ReplaceChild(reference, note);
        }

        if (order.Count == 0)
        {
            return;
        }

        var section = document.CreateElement("section");
        section.SetAttribute("class", "footnotes");
        var list = document.CreateElement("ol");
        foreach (var key in order)
        {
            var item = document.CreateElement("li");
            item.SetAttribute("id", "fn-" + key);
            item.InnerHtml = definitions[key];
            UnwrapDefinitionWrappers(item);
            list.AppendChild(item);
        }

        section.AppendChild(list);
        (container ?? root).AppendChild(section);
    }
}
