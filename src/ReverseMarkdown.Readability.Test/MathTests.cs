using AngleSharp.Html.Parser;
using ReverseMarkdown.Readability.Internal;

namespace ReverseMarkdown.Readability.Test;

public class MathTests
{
    private static readonly Converter GitHub = new(new Config { Flavor = Config.MarkdownFlavor.GitHub });

    private const string Filler =
        "<p>This paragraph is here so that the article has enough ordinary prose to be chosen as the main content of the page.</p>";

    private static string Extract(string body) =>
        GitHub.ExtractMainContent($"<html><body><article>{Filler}{body}</article></body></html>").Markdown;

    [Fact]
    public void Katex_uses_the_tex_annotation_once()
    {
        var markdown = Extract("""
            <p>Inline <span class="katex"><span class="katex-mathml"><math><semantics><mrow><msup><mi>x</mi><mn>2</mn></msup></mrow>
            <annotation encoding="application/x-tex">x^2</annotation></semantics></math></span>
            <span class="katex-html" aria-hidden="true"><span class="mord">x</span><span class="msupsub">2</span></span></span> here.</p>
            """);

        Assert.Contains("Inline $x^2$ here.", markdown);
    }

    [Fact]
    public void Katex_display_becomes_display_math()
    {
        var markdown = Extract("""
            <p><span class="katex-display"><span class="katex"><span class="katex-mathml"><math display="block"><semantics><mi>y</mi>
            <annotation encoding="application/x-tex">\frac{a}{b}</annotation></semantics></math></span></span></span></p>
            """);

        Assert.Contains(@"$$\frac{a}{b}$$", markdown);
    }

    [Fact]
    public void MathJax_2_scripts_are_read_before_scripts_are_removed()
    {
        var markdown = Extract("""
            <p>Energy <span class="MathJax_Preview"></span><span class="MathJax" id="MathJax-Element-1-Frame">rendered</span><script type="math/tex" id="MathJax-Element-1">E = mc^2</script> holds.</p>
            <script type="math/tex; mode=display">\sum_{i=1}^n i</script>
            """);

        Assert.Contains("Energy $E = mc^2$ holds.", markdown);
        Assert.Contains(@"$$\sum_{i=1}^n i$$", markdown);
        Assert.DoesNotContain("rendered", markdown);
    }

    [Fact]
    public void Data_attributes_carry_the_source()
    {
        var markdown = Extract("""<p>Logic: <span data-math="\forall x">rendered glyphs</span>.</p>""");

        Assert.Contains(@"Logic: $\forall x$.", markdown);
        Assert.DoesNotContain("glyphs", markdown);
    }

    [Fact]
    public void Latex_image_services_are_decoded()
    {
        var markdown = Extract("""<p>Fraction <img src="https://latex.codecogs.com/svg.image?%5Cfrac%7Ba%7D%7Bb%7D" alt="fraction"> inline.</p>""");

        Assert.Contains(@"Fraction $\frac{a}{b}$ inline.", markdown);
    }

    [Fact]
    public void Alttext_is_used_for_bare_mathml()
    {
        var markdown = Extract("""<p>Area <math alttext="\pi r^2"><mi>π</mi><msup><mi>r</mi><mn>2</mn></msup></math>.</p>""");

        Assert.Contains(@"Area $\pi r^2$.", markdown);
    }

    [Fact]
    public void Literal_markup_in_latex_is_text_not_html()
    {
        var markdown = Extract("""<p>Code <span data-latex="\texttt{&lt;div&gt;}">x</span>.</p>""");

        Assert.Contains(@"$\texttt{<div>}$", markdown);
    }

    [Theory]
    [InlineData("<math><mfrac><mi>a</mi><mi>b</mi></mfrac></math>", @"\frac{a}{b}")]
    [InlineData("<math><msqrt><mi>x</mi></msqrt></math>", @"\sqrt{x}")]
    [InlineData("<math><mroot><mn>8</mn><mn>3</mn></mroot></math>", @"\sqrt[3]{8}")]
    [InlineData("<math><msubsup><mi>a</mi><mi>k</mi><mn>2</mn></msubsup></math>", "a_k^2")]
    [InlineData("<math><msup><mrow><mo>(</mo><mi>a</mi><mo>+</mo><mi>b</mi><mo>)</mo></mrow><mn>2</mn></msup></math>", "{(a+b)}^2")]
    [InlineData("<math><mover><mi>F</mi><mo>→</mo></mover></math>", @"\vec{F}")]
    [InlineData("<math><munderover><mo>∑</mo><mrow><mi>i</mi><mo>=</mo><mn>1</mn></mrow><mi>n</mi></munderover></math>", @"\sum_{i=1}^n")]
    [InlineData("<math><mi>α</mi><mo>≤</mo><mi>β</mi></math>", @"\alpha\leq\beta")]
    [InlineData("<math><mi>sin</mi><mi>x</mi></math>", @"\sin x")]
    [InlineData("<math><mi mathvariant=\"bold\">B</mi></math>", @"\mathbf{B}")]
    [InlineData("<math><mtable><mtr><mtd><mi>x</mi></mtd><mtd><mi>y</mi></mtd></mtr><mtr><mtd><mi>u</mi></mtd><mtd><mi>v</mi></mtd></mtr></mtable></math>",
        @"\begin{aligned}x & y \\ u & v\end{aligned}")]
    public void MathML_converts_to_latex(string mathml, string expected)
    {
        var document = new HtmlParser().ParseDocument("<body>" + mathml + "</body>");
        var math = document.Body!.GetElementsByTagName("math")[0];

        Assert.Equal(expected, MathMLToLatex.Convert(math));
    }
}
