namespace ReverseMarkdown.Readability.Test;

public class FootnoteTests
{
    private static readonly Converter GitHub = new(new Config { Flavor = Config.MarkdownFlavor.GitHub });

    private const string Filler =
        "<p>This paragraph is here so that the article has enough ordinary prose to be chosen as the main content of the page.</p>";

    // The converter writes Environment.NewLine (CRLF on Windows); expectations use "\n".
    private static string Extract(string body, string after = "") =>
        GitHub.ExtractMainContent($"<html><body><article>{Filler}{body}</article>{after}</body></html>").Markdown.ReplaceLineEndings("\n");

    [Fact]
    public void Data_definition_points_at_a_hidden_note()
    {
        var markdown = Extract("""
            <p>A claim<span data-definition="note-a"><a href="#">*</a></span> worth checking.</p>
            <aside id="note-a" style="display:none">The source for the claim.</aside>
            """);

        Assert.Contains("A claim[^1] worth checking.", markdown);
        Assert.Contains("[^1]: The source for the claim.", markdown);
    }

    [Fact]
    public void Bare_sup_numbers_link_to_a_footnotes_block_outside_the_article()
    {
        var markdown = Extract(
            "<p>First point<sup>1</sup> and second point<sup>2</sup>.</p>",
            "<div class=\"post-footnotes\"><h4>Footnotes</h4><p><sup>1</sup> The first note.</p><p><sup>2</sup> The second note.</p></div>");

        Assert.Contains("First point[^1] and second point[^2].", markdown);
        Assert.Contains("[^1]: The first note.", markdown);
        Assert.Contains("[^2]: The second note.", markdown);
    }

    [Fact]
    public void Sidenote_asides_with_numbered_lists_become_footnotes()
    {
        var markdown = Extract("""
            <div><p>We built a library.<sup>1</sup></p></div><aside><ol start="1"><li>A small joke.</li></ol></aside>
            <div><p>It has benefits.<sup>2</sup></p></div><aside><ol start="2"><li>More than these.</li></ol></aside>
            """);

        Assert.Contains("We built a library.[^1]", markdown);
        Assert.Contains("[^1]: A small joke.", markdown);
        Assert.Contains("[^2]: More than these.", markdown);
    }

    [Fact]
    public void Linked_notes_with_an_inline_sidenote_appear_once()
    {
        var markdown = Extract("""
            <p>A note<sup><a id="ref-1" href="#footnote-1">1</a></sup><span class="sidenote">The note text.</span> continues.</p>
            <div class="footnotes"><div class="footnote-definition"><sup id="footnote-1"><a href="#ref-1">1</a></sup>
            <div class="footnote-body"><p>The note text.</p></div></div></div>
            """);

        Assert.Contains("A note[^1] continues.", markdown);
        Assert.Contains("[^1]: The note text.", markdown);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(markdown, "The note text"));
    }

    [Fact]
    public void Superscripts_without_a_matching_note_stay_superscripts()
    {
        var markdown = Extract("<p>The area grows as r<sup>2</sup> while the volume grows as r<sup>3</sup>.</p>");

        Assert.Contains("r<sup>2</sup>", markdown);
        Assert.DoesNotContain("[^2]", markdown);
    }

    [Fact]
    public void Latexml_footnote_marks_are_not_repeated()
    {
        var markdown = Extract("""
            <p>Ada Lovelace<sup>1</sup><span class="ltx_note ltx_role_footnotemark"><sup class="ltx_note_mark">1</sup>
            <span class="ltx_note_outer"><span class="ltx_note_content">footnotemark: 1</span></span></span> wrote it.</p>
            """);

        Assert.DoesNotContain("footnotemark", markdown);
    }
}
