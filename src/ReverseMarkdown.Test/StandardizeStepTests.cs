using System.Text.RegularExpressions;
using ReverseMarkdown.Preprocessing;
using Xunit;

namespace ReverseMarkdown.Test
{
    // The standardizing preprocessing steps: generator markup (math renderers, syntax highlighters,
    // footnote plugins, card links, permalinks) rewritten into shapes the converter reads.
    public class StandardizeStepTests
    {
        private static string Norm(string s) => s.Replace("\r\n", "\n").Trim();

        private static string Convert(string html, System.Action<HtmlPreprocessor> configure,
            Config.MarkdownFlavor flavor = Config.MarkdownFlavor.Default)
        {
            var config = new Config { Flavor = flavor };
            configure(config.Preprocess);
            return Norm(new Converter(config).Convert(html));
        }

        private static string Math(string html) => Convert(html, p => p.StandardizeMath(), Config.MarkdownFlavor.Pandoc);

        // ---- StandardizeMath ----

        [Fact]
        public void Math_katex_uses_the_tex_annotation_once()
        {
            var md = Math(
                "<p>Inline <span class=\"katex\"><span class=\"katex-mathml\"><math><semantics><msup><mi>x</mi><mn>2</mn></msup>" +
                "<annotation encoding=\"application/x-tex\">x^2</annotation></semantics></math></span>" +
                "<span class=\"katex-html\" aria-hidden=\"true\">x2</span></span> here.</p>");

            Assert.Equal("Inline $x^2$ here.", md);
        }

        [Fact]
        public void Math_katex_display_becomes_display_math()
        {
            var md = Math(
                "<p><span class=\"katex-display\"><span class=\"katex\"><span class=\"katex-mathml\"><math display=\"block\"><semantics><mi>y</mi>" +
                "<annotation encoding=\"application/x-tex\">\\frac{a}{b}</annotation></semantics></math></span></span></span></p>");

            Assert.Equal("$$\\frac{a}{b}$$", md);
        }

        [Fact]
        public void Math_mathjax_2_scripts_are_read_and_the_rendering_dropped()
        {
            var md = Math(
                "<p>Energy <span class=\"MathJax_Preview\"></span><span class=\"MathJax\" id=\"MathJax-Element-1-Frame\">rendered</span>" +
                "<script type=\"math/tex\" id=\"MathJax-Element-1\">E = mc^2</script> holds.</p>");

            Assert.Equal("Energy $E = mc^2$ holds.", md);
        }

        [Fact]
        public void Math_data_attributes_carry_the_source()
        {
            Assert.Equal("Logic: $\\forall x$.", Math("<p>Logic: <span data-math=\"\\forall x\">rendered glyphs</span>.</p>"));
        }

        [Fact]
        public void Math_latex_image_services_are_decoded()
        {
            var md = Math("<p>Fraction <img src=\"https://latex.codecogs.com/svg.image?%5Cfrac%7Ba%7D%7Bb%7D\" alt=\"fraction\"> inline.</p>");

            Assert.Equal("Fraction $\\frac{a}{b}$ inline.", md);
        }

        [Fact]
        public void Math_alttext_is_used_for_bare_mathml()
        {
            Assert.Equal("Area $\\pi r^2$.", Math("<p>Area <math alttext=\"\\pi r^2\"><mi>π</mi><msup><mi>r</mi><mn>2</mn></msup></math>.</p>"));
        }

        [Fact]
        public void Math_literal_markup_in_latex_stays_text()
        {
            Assert.Equal("Code $\\texttt{<div>}$.", Math("<p>Code <span data-latex=\"\\texttt{&lt;div&gt;}\">x</span>.</p>"));
        }

        [Fact]
        public void Math_leaves_no_marker_attributes_behind()
        {
            var config = new Config();
            config.Preprocess.StandardizeMath();

            var html = new Converter(config).Preprocess("<p><span data-math=\"x\">x</span></p>");

            Assert.DoesNotContain("data-rm", html);
        }

        [Theory]
        [InlineData("<mfrac><mi>a</mi><mi>b</mi></mfrac>", @"\frac{a}{b}")]
        [InlineData("<msqrt><mi>x</mi></msqrt>", @"\sqrt{x}")]
        [InlineData("<mroot><mn>8</mn><mn>3</mn></mroot>", @"\sqrt[3]{8}")]
        [InlineData("<msubsup><mi>a</mi><mi>k</mi><mn>2</mn></msubsup>", "a_k^2")]
        [InlineData("<msup><mrow><mo>(</mo><mi>a</mi><mo>+</mo><mi>b</mi><mo>)</mo></mrow><mn>2</mn></msup>", "{(a+b)}^2")]
        [InlineData("<mover><mi>F</mi><mo>→</mo></mover>", @"\vec{F}")]
        [InlineData("<munderover><mo>∑</mo><mrow><mi>i</mi><mo>=</mo><mn>1</mn></mrow><mi>n</mi></munderover>", @"\sum_{i=1}^n")]
        [InlineData("<mi>α</mi><mo>≤</mo><mi>β</mi>", @"\alpha\leq\beta")]
        [InlineData("<mi>sin</mi><mi>x</mi>", @"\sin x")]
        [InlineData("<mi mathvariant=\"bold\">B</mi>", @"\mathbf{B}")]
        [InlineData("<mtable><mtr><mtd><mi>x</mi></mtd><mtd><mi>y</mi></mtd></mtr><mtr><mtd><mi>u</mi></mtd><mtd><mi>v</mi></mtd></mtr></mtable>",
            @"\begin{aligned}x & y \\ u & v\end{aligned}")]
        public void Math_mathml_without_a_tex_source_converts_to_latex(string mathml, string latex)
        {
            Assert.Equal("$" + latex + "$", Math("<p><math>" + mathml + "</math></p>"));
        }

        // ---- StandardizeCodeBlocks ----

        private static string Code(string html) => Convert(html, p => p.StandardizeCodeBlocks());

        [Fact]
        public void Code_line_number_spans_are_dropped()
        {
            var md = Code("<div class=\"highlight\"><pre><span class=\"lineno\">1</span>import os\n<span class=\"lineno\">2</span>import sys</pre></div>");

            Assert.Equal("```\nimport os\nimport sys\n```", md);
        }

        [Fact]
        public void Code_gutter_table_keeps_only_the_code_cell()
        {
            var md = Code(
                "<figure class=\"highlight cpp\"><table><tr>" +
                "<td class=\"gutter\"><pre><span class=\"line\">1</span><br><span class=\"line\">2</span><br></pre></td>" +
                "<td class=\"code\"><pre><span class=\"line\">int x = 1;</span><br><span class=\"line\">return x;</span><br></pre></td>" +
                "</tr></table></figure>");

            Assert.Equal("```cpp\nint x = 1;\nreturn x;\n```", md);
        }

        [Fact]
        public void Code_a_number_only_column_is_a_gutter_whatever_its_class()
        {
            var md = Code(
                "<table class=\"lntable\"><tr><td class=\"lntd\"><pre><code><span class=\"lnt\">1\n</span><span class=\"lnt\">2\n</span></code></pre></td>" +
                "<td class=\"lntd\"><pre><code class=\"language-go\" data-lang=\"go\">a := 1\nb := 2</code></pre></td></tr></table>");

            Assert.Equal("```go\na := 1\nb := 2\n```", md);
        }

        [Fact]
        public void Code_counting_first_children_are_a_positional_gutter()
        {
            var md = Code("<pre><div class=\"row\"><span>1</span><div>alpha</div></div><div class=\"row\"><span>2</span><div>beta</div></div></pre>");

            Assert.Equal("```\nalpha\nbeta\n```", md);
        }

        [Fact]
        public void Code_toolbar_label_and_copy_button_do_not_leak()
        {
            var md = Code("<div class=\"code-block\"><div class=\"toolbar\"><span>python</span><button>Copy</button></div><pre><code>print(\"hi\")</code></pre></div>");

            Assert.Equal("```python\nprint(\"hi\")\n```", md);
        }

        [Fact]
        public void Code_lines_as_blocks_become_newlines()
        {
            var md = Code("<pre><div class=\"cm-content\"><div class=\"cm-line\">first()</div><div class=\"cm-line\">second()</div></div></pre>");

            Assert.Equal("```\nfirst()\nsecond()\n```", md);
        }

        [Fact]
        public void Code_a_pre_in_a_table_cell_keeps_the_rest_of_the_row()
        {
            var md = Code("<table><tr><td><pre>typedef int size_t;</pre></td><td>(since C++17)</td></tr></table>");

            Assert.Contains("(since C++17)", md);
            Assert.Contains("typedef int size_t;", md);
        }

        // ---- StandardizeFootnotes ----

        private static string Notes(string html) => Convert(html, p => p.StandardizeFootnotes(), Config.MarkdownFlavor.Pandoc);

        [Fact]
        public void Footnotes_data_definition_points_at_a_hidden_note()
        {
            var md = Notes(
                "<article><p>A claim<span data-definition=\"note-a\"><a href=\"#\">*</a></span> worth checking.</p>" +
                "<aside id=\"note-a\" style=\"display:none\">The source for the claim.</aside></article>");

            Assert.Equal("A claim[^1] worth checking.\n\n[^1]: The source for the claim.", md);
        }

        [Fact]
        public void Footnotes_bare_sup_numbers_link_to_a_labelled_block()
        {
            var md = Notes(
                "<article><p>First point<sup>1</sup> and second point<sup>2</sup>.</p></article>" +
                "<div class=\"post-footnotes\"><h4>Footnotes</h4><p><sup>1</sup> The first note.</p><p><sup>2</sup> The second note.</p></div>");

            Assert.Equal("First point[^1] and second point[^2].\n\n[^1]: The first note.\n\n[^2]: The second note.", md);
        }

        [Fact]
        public void Footnotes_linked_notes_with_an_inline_sidenote_appear_once()
        {
            var md = Notes(
                "<article><p>A note<sup><a id=\"ref-1\" href=\"#footnote-1\">1</a></sup><span class=\"sidenote\">The note text.</span> continues.</p>" +
                "<div class=\"footnotes\"><div class=\"footnote-definition\"><sup id=\"footnote-1\"><a href=\"#ref-1\">1</a></sup>" +
                "<div class=\"footnote-body\"><p>The note text.</p></div></div></div></article>");

            Assert.StartsWith("A note[^1] continues.", md);
            Assert.Contains("[^1]: The note text.", md);
            Assert.Single(Regex.Matches(md, "The note text"));
        }

        [Fact]
        public void Footnotes_a_single_note_drops_its_number_label()
        {
            var md = Notes(
                "<p>A claim<sup><a href=\"#footnote-1\">1</a></sup>.</p>" +
                "<div class=\"footnotes\"><div><sup id=\"footnote-1\">1</sup><p>The source.</p></div></div>");

            Assert.Equal("A claim[^1].\n\n[^1]: The source.", md);
        }

        [Fact]
        public void Footnotes_superscripts_without_a_matching_note_stay_superscripts()
        {
            var md = Notes("<p>The area grows as r<sup>2</sup> while the volume grows as r<sup>3</sup>.</p>");

            Assert.Equal("The area grows as r^2^ while the volume grows as r^3^.", md);
        }

        [Fact]
        public void Footnotes_latexml_inline_notes_become_footnotes()
        {
            var md = Notes(
                "<article><p>A claim<span class=\"ltx_note ltx_role_footnote\"><sup class=\"ltx_note_mark\">1</sup>" +
                "<span class=\"ltx_note_outer\"><span class=\"ltx_note_content\"><sup class=\"ltx_note_mark\">1</sup>" +
                "<span class=\"ltx_tag ltx_tag_note\">1</span>The note.</span></span></span>.</p></article>");

            Assert.Equal("A claim[^1].\n\n[^1]: The note.", md);
        }

        // ---- RestructureBlockLinks ----

        [Fact]
        public void BlockLinks_card_link_moves_onto_its_heading()
        {
            var md = Convert("<a href=\"/posts/1\"><h3>Post title</h3><p>A short summary.</p></a>", p => p.RestructureBlockLinks());

            Assert.Equal("### [Post title](/posts/1)\n\nA short summary.", md);
        }

        [Fact]
        public void BlockLinks_without_a_heading_are_unwrapped()
        {
            var md = Convert("<a href=\"/x\"><div><p>One.</p><p>Two.</p></div></a>", p => p.RestructureBlockLinks());

            Assert.Equal("One.\n\nTwo.", md);
        }

        [Fact]
        public void BlockLinks_leave_ordinary_links_alone()
        {
            Assert.Equal("See [docs](/docs).", Convert("<p>See <a href=\"/docs\">docs</a>.</p>", p => p.RestructureBlockLinks()));
        }

        // ---- RemoveHeadingPermalinks ----

        [Theory]
        [InlineData("<h2 id=\"s\">Setup <a href=\"#s\">#</a></h2>")]
        [InlineData("<h2 id=\"s\">Setup <a href=\"#s\">¶</a></h2>")]
        [InlineData("<h2 id=\"s\">Setup <a class=\"anchor\" href=\"#s\"><svg viewBox=\"0 0 1 1\"></svg></a></h2>")]
        public void Permalinks_in_headings_are_removed(string html)
        {
            Assert.Equal("## Setup", Convert(html, p => p.RemoveHeadingPermalinks()));
        }

        [Fact]
        public void Permalinks_back_to_the_page_url_are_recognized()
        {
            var md = Convert("<h2 id=\"s\">Setup <a href=\"https://example.com/guide#s\">#</a></h2>",
                p => p.RemoveHeadingPermalinks("https://example.com/guide"));

            Assert.Equal("## Setup", md);
        }

        [Fact]
        public void Permalinks_keep_real_links_and_text_anchors()
        {
            var md = Convert("<h2>See <a href=\"#install\">Install</a></h2><p>Jump <a href=\"#top\">#</a></p>",
                p => p.RemoveHeadingPermalinks());

            Assert.Equal("## See [Install](#install)\n\nJump [#](#top)", md);
        }

        [Fact]
        public void Permalinks_page_url_must_be_absolute()
        {
            Assert.Throws<System.ArgumentException>(() => new Config().Preprocess.RemoveHeadingPermalinks("guide/x"));
        }
    }
}
