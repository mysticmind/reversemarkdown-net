using System;
using System.Collections.Generic;
using System.Linq;
using AngleSharp.Dom;

namespace ReverseMarkdown.Readability.Internal;

// Rewrites footnote markup the converter does not recognize into the shape it does:
// <a href="#fn-N">N</a> references and a <section class="footnotes"> list of <li id="fn-N">.
// Runs before hidden elements are removed, because inline footnotes are usually hidden until
// clicked or hovered.
internal static class FootnoteStandardizer
{
    public static void Apply(IDocument document)
    {
        if (document.Body is null)
        {
            return;
        }

        InlineNotes(document, ".ltx_note.ltx_role_footnote", ".ltx_note_mark", ".ltx_note_content", ".ltx_note_mark, .ltx_tag");
    }

    // LaTeXML (arXiv) writes each footnote inline: a visible mark, then the note itself hidden in
    // a sibling span. The same note can be referenced more than once with the same mark.
    private static void InlineNotes(IDocument document, string noteSelector, string markSelector, string contentSelector, string removeFromContent)
    {
        var notes = document.QuerySelectorAll(noteSelector).ToList();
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
            list.AppendChild(item);
        }

        section.AppendChild(list);
        (container ?? document.Body!).AppendChild(section);
    }
}
