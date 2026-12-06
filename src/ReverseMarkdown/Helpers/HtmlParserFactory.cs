using System;
using System.Collections.Generic;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace ReverseMarkdown.Helpers
{
    /// <summary>
    /// Creates the parser the converter uses when the caller supplies no browsing context. It is
    /// AngleSharp's default parser, configured the way <c>new HtmlParser()</c> configures it, except
    /// that attribute changes reach AngleSharp's attribute observer only for the attribute names
    /// that observer watches.
    /// </summary>
    internal static class HtmlParserFactory
    {
        private static readonly IConfiguration Configuration = AngleSharp.Configuration.Default
            .Without<IAttributeObserver>()
            .With(new WatchedAttributesObserver());

        public static HtmlParser Create()
        {
            // new HtmlParser() registers itself as the context's only HTML parser, so fragment
            // parsing (InnerHtml and the like) goes through the same parser. The context is
            // needed to construct the parser, so register it through a factory that returns it.
            HtmlParser parser = null!;
            var context = BrowsingContext.New(Configuration.WithOnly<IHtmlParser>(_ => parser));
            parser = new HtmlParser(new HtmlParserOptions(), context);
            return parser;
        }

        /// <summary>
        /// Forwards to AngleSharp's <see cref="DefaultAttributeObserver"/> only the attributes it
        /// has handlers for. That observer runs every one of its handlers for every attribute set,
        /// each checking the element type and attribute name, so during parsing it cost time on
        /// every attribute of every element, mostly for names no handler watches.
        /// </summary>
        internal sealed class WatchedAttributesObserver : IAttributeObserver
        {
            private static readonly IAttributeObserver Inner = new DefaultAttributeObserver();

            // Every name DefaultAttributeObserver registers a handler for (AngleSharp 1.5.2). A name
            // missing here would skip that handler; a test compares this list with AngleSharp's.
            internal static readonly HashSet<string> Watched = new(StringComparer.Ordinal)
            {
                AttributeNames.Class, AttributeNames.CrossOrigin, AttributeNames.Data,
                AttributeNames.Disabled, AttributeNames.DropZone, AttributeNames.For,
                AttributeNames.Headers, AttributeNames.Href, AttributeNames.Media, AttributeNames.Ping,
                AttributeNames.Rel, AttributeNames.Sandbox, AttributeNames.Sizes, AttributeNames.Src,
                AttributeNames.SrcDoc, AttributeNames.SrcSet, AttributeNames.Type, AttributeNames.Value,
            };

            public void NotifyChange(IElement host, string name, string? value)
            {
                if (Watched.Contains(name))
                {
                    Inner.NotifyChange(host, name, value);
                }
            }
        }
    }
}
