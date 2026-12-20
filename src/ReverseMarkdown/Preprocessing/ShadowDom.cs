using System.Collections.Generic;
using System.Linq;
using AngleSharp.Dom;

namespace ReverseMarkdown.Preprocessing;

/// <summary>
/// Moves declarative shadow DOM content (<c>&lt;template shadowrootmode&gt;</c>, which the parser
/// attaches as a shadow root) back into the document, composed the way a browser renders it: the
/// shadow tree replaces the host's children, and each <c>&lt;slot&gt;</c> takes the light-DOM
/// children assigned to it, or its own fallback content when none are.
/// </summary>
internal static class ShadowDom
{
    public static void Flatten(IDocument document)
    {
        var pending = new Queue<IElement>(FindHosts(document.DocumentElement!));
        while (pending.Count > 0)
        {
            var host = pending.Dequeue();
            Compose(host);

            // The shadow tree can itself hold shadow hosts, now part of the light tree.
            foreach (var nested in FindHosts(host))
            {
                pending.Enqueue(nested);
            }
        }
    }

    private static IEnumerable<IElement> FindHosts(IElement root) =>
        root.QuerySelectorAll("*").Where(static e => e.ShadowRoot is { HasChildNodes: true }).ToList();

    private static void Compose(IElement host)
    {
        var shadowRoot = host.ShadowRoot!;
        var light = host.ChildNodes.ToList();
        var assigned = new HashSet<INode>();

        // QuerySelectorAll does not enter nested shadow roots, so these are this tree's slots only.
        foreach (var slot in shadowRoot.QuerySelectorAll("slot").ToList())
        {
            var name = slot.GetAttribute("name") ?? string.Empty;
            var nodes = light.Where(n => !assigned.Contains(n) && SlotName(n) is { } slotName && slotName == name).ToList();
            var replacement = nodes.Count > 0 ? nodes : slot.ChildNodes.ToList();
            foreach (var node in nodes)
            {
                assigned.Add(node);

                // The attribute only routes the node; left on, it would keep a plain element as raw HTML.
                (node as IElement)?.RemoveAttribute("slot");
            }

            var parent = slot.Parent!;
            foreach (var node in replacement)
            {
                parent.InsertBefore(node, slot);
            }

            slot.Remove();
        }

        // Light-DOM children no slot took are not rendered, as in a browser.
        foreach (var node in light.Where(n => !assigned.Contains(n)))
        {
            node.Parent?.RemoveChild(node);
        }

        foreach (var node in shadowRoot.ChildNodes.ToList())
        {
            host.AppendChild(node);
        }
    }

    // The slot a light-DOM child goes to: elements by their slot attribute, text to the default
    // slot. Comments and other nodes are never slotted.
    private static string? SlotName(INode node) => node switch
    {
        IElement element => element.GetAttribute("slot") ?? string.Empty,
        IText => string.Empty,
        _ => null,
    };
}
