using ReverseMarkdown;
using Xunit;

namespace ReverseMarkdown.Test
{
    // Phase E: math (\(..\) vs $..$) and abbreviations.
    public class MathAndAbbrTests
    {
        private static string Norm(string s) => s.Replace("\r\n", "\n").Trim();

        private static string Render(string html, Config.MarkdownFlavor flavor)
        {
            var converter = new Converter(new Config());
            return Norm(converter.Render(converter.Parse(html), flavor));
        }

        [Theory]
        [InlineData(Config.MarkdownFlavor.MultiMarkdown, "x \\(a^2\\) y")]
        [InlineData(Config.MarkdownFlavor.Pandoc, "x $a^2$ y")]
        [InlineData(Config.MarkdownFlavor.GitHub, "x $a^2$ y")]
        public void Inline_math_per_flavor(Config.MarkdownFlavor flavor, string expected)
        {
            // Pandoc-style HTML where the TeX is wrapped in \(..\).
            Assert.Equal(expected, Render("<p>x <span class=\"math inline\">\\(a^2\\)</span> y</p>", flavor));
        }

        [Theory]
        [InlineData(Config.MarkdownFlavor.MultiMarkdown, "\\[a^2\\]")]
        [InlineData(Config.MarkdownFlavor.Pandoc, "$$a^2$$")]
        [InlineData(Config.MarkdownFlavor.GitHub, "$$a^2$$")]
        public void Display_math_per_flavor(Config.MarkdownFlavor flavor, string expected)
        {
            Assert.Equal(expected, Render("<p><span class=\"math display\">\\[a^2\\]</span></p>", flavor));
        }

        // "math" must be a whole class name: KaTeX wraps its MathML copy in "katex-mathml",
        // and classes such as "mathematics" or "math-note" are not math elements.
        [Theory]
        // A classed span is a Pandoc bracketed span, not math.
        [InlineData("<p>x <span class=\"katex-mathml\">a</span> y</p>", "x [a]{.katex-mathml} y")]
        [InlineData("<p>x <span class=\"mathematics\">a</span> y</p>", "x [a]{.mathematics} y")]
        [InlineData("<p>x <code class=\"math-note\">a</code> y</p>", "x `a` y")]
        public void Class_merely_containing_math_is_not_math(string html, string expected)
        {
            Assert.Equal(expected, Render(html, Config.MarkdownFlavor.Pandoc));
        }

        // Likewise "display" must be a whole class name to make math display math.
        [Fact]
        public void Display_must_be_a_whole_class_name()
        {
            Assert.Equal("x $a$ y", Render("<p>x <span class=\"math inline displayed-later\">a</span> y</p>", Config.MarkdownFlavor.Pandoc));
        }

        [Fact]
        public void Math_in_code_element_is_detected()
        {
            Assert.Equal("$a$", Render("<p><code class=\"math inline\">a</code></p>", Config.MarkdownFlavor.Pandoc));
        }

        [Fact]
        public void MultiMarkdown_appends_abbreviation_definitions()
        {
            var html = "<p>The <abbr title=\"HyperText Markup Language\">HTML</abbr> spec.</p>";
            Assert.Equal("The HTML spec.\n\n*[HTML]: HyperText Markup Language",
                Render(html, Config.MarkdownFlavor.MultiMarkdown));
        }

        [Fact]
        public void Default_flavor_keeps_abbr_text_only()
        {
            var html = "<p>The <abbr title=\"HyperText Markup Language\">HTML</abbr> spec.</p>";
            Assert.Equal("The HTML spec.", Render(html, Config.MarkdownFlavor.Default));
        }
    }
}
