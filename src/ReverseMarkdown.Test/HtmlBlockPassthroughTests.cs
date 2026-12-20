using Xunit;

namespace ReverseMarkdown.Test
{
    // Convert in the CommonMark-based flavors: when HTML is passed through as an HTML block, and how
    // inline elements come out with CommonMarkUseHtmlInlineTags turned off.
    public class HtmlBlockPassthroughTests
    {
        private static string Convert(string html, Config.MarkdownFlavor flavor, bool? passThrough = null,
            bool htmlInlineTags = true) =>
            new Converter(new Config
            {
                Flavor = flavor,
                CommonMarkPassThroughHtmlBlocks = passThrough,
                CommonMarkUseHtmlInlineTags = htmlInlineTags,
                Formatting = { OutputLineEnding = "\n" },
            }).Convert(html);

        [Theory]
        [InlineData("<h1>Title</h1><p>Body</p>", "# Title\n\nBody")]
        [InlineData("<div><p>Hello</p></div>", "Hello")]
        [InlineData("<div class=\"post\"><div><h2>Nested</h2><p>Body <b>x</b></p></div></div>", "## Nested\n\nBody <b>x</b>")]
        [InlineData("<p>Hello</p><!-- tracking -->", "Hello\n\n<!-- tracking -->")]
        [InlineData("<html><body><h2>Page</h2></body></html>", "## Page")]
        [InlineData("</div><p>After a stray close tag</p>", "After a stray close tag")]
        public void GitHub_converts_html_blocks_by_default(string html, string expected) =>
            Assert.Equal(expected, Convert(html, Config.MarkdownFlavor.GitHub));

        [Theory]
        [InlineData("<h1>Title</h1><p>Body</p>")]
        [InlineData("<p>Hello</p><!-- tracking -->")]
        public void CommonMark_passes_html_blocks_through_by_default(string html) =>
            Assert.Equal(html, Convert(html, Config.MarkdownFlavor.CommonMark));

        [Fact]
        public void GitHub_passes_html_blocks_through_when_asked()
        {
            const string html = "<h1>Title</h1><p>Body</p>";

            Assert.Equal(html, Convert(html, Config.MarkdownFlavor.GitHub, passThrough: true));
        }

        [Fact]
        public void CommonMark_keeps_divs_as_html_by_default()
        {
            var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.CommonMark });

            Assert.Equal("<div><p>Hello</p></div>", converter.Render(converter.Parse("<div><p>Hello</p></div>")).Trim());
        }

        [Fact]
        public void CommonMark_converts_html_blocks_when_asked() =>
            Assert.Equal("# Title\n\nBody", Convert("<h1>Title</h1><p>Body</p>", Config.MarkdownFlavor.CommonMark, passThrough: false));

        [Theory]
        [InlineData(Config.MarkdownFlavor.Default)]
        [InlineData(Config.MarkdownFlavor.MultiMarkdown)]
        [InlineData(Config.MarkdownFlavor.Pandoc)]
        public void Other_flavors_never_pass_html_through(Config.MarkdownFlavor flavor) =>
            Assert.Equal("# Title", Convert("<h1>Title</h1>", flavor, passThrough: true));

        [Fact]
        public void GitHub_markdown_inline_keeps_html_for_tags_without_markdown() =>
            Assert.Equal(
                "An **idea**, [link](https://x.com), ~~old~~, x<sup>2</sup>, <kbd>Ctrl</kbd>",
                Convert(
                    "<p>An <b>idea</b>, <a href=\"https://x.com\">link</a>, <del>old</del>, x<sup>2</sup>, <kbd>Ctrl</kbd></p>",
                    Config.MarkdownFlavor.GitHub, htmlInlineTags: false));

        [Fact]
        public void CommonMark_markdown_inline_keeps_html_for_strikethrough() =>
            Assert.Equal(
                "An *idea* and <del>old</del>",
                Convert("<p>An <em>idea</em> and <del>old</del></p>", Config.MarkdownFlavor.CommonMark,
                    passThrough: false, htmlInlineTags: false));
    }
}
