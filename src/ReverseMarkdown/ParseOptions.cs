namespace ReverseMarkdown
{
    /// <summary>
    /// Per-call options for <see cref="Converter.Parse(string, ParseOptions)"/>. Unlike
    /// <see cref="Config"/>, they apply to a single parse, so one converter can be shared across
    /// threads while callers choose different options.
    /// </summary>
    public sealed class ParseOptions
    {
        /// <summary>
        /// Write inline elements (links, emphasis, images, code) as Markdown even in the
        /// CommonMark-based flavors, where <see cref="Config.CommonMarkUseHtmlInlineTags"/> otherwise
        /// keeps them as raw HTML for faithful round-trips. Use it when readable Markdown matters
        /// more than round-trip fidelity. Default false.
        /// </summary>
        public bool MarkdownInline { get; set; }
    }
}
