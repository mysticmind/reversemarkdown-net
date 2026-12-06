using ReverseMarkdown.Readability.Internal;

namespace ReverseMarkdown.Readability.Test;

public class ExtractMainContentTests
{
    private static readonly Converter Converter = new(new Config { Flavor = Config.MarkdownFlavor.GitHub });

    private const string Article = """
        <html><head><title>Test Page</title></head><body>
        <nav><a href="/">Home</a><a href="/about">About</a></nav>
        <article>
          <p class="byline">By Sam</p>
          <p>The first paragraph has enough words in it to count as real content for the extractor, with a comma or two.</p>
          <div class="share-buttons"><a href="#">Share</a><a href="#">Post</a></div>
          <p>The second paragraph adds more words, so the article clears the minimum length the extractor looks for.</p>
          <p class="note">Keep this note.</p>
        </article>
        <aside class="sidebar"><p>Sidebar text that should never appear in the output.</p></aside>
        </body></html>
        """;

    [Fact]
    public void Chooses_the_article_and_drops_page_furniture()
    {
        var result = Converter.ExtractMainContent(Article);

        Assert.Equal(ExtractionSource.Candidate, result.Source);
        Assert.Contains("The first paragraph", result.Markdown);
        Assert.DoesNotContain("Home", result.Markdown);
        Assert.DoesNotContain("Sidebar", result.Markdown);
        Assert.DoesNotContain("Share", result.Markdown);
    }

    [Fact]
    public void ContentSelector_skips_scoring()
    {
        var result = Converter.ExtractMainContent(Article, new ExtractOptions { ContentSelector = "aside" });

        Assert.Equal(ExtractionSource.ContentSelector, result.Source);
        Assert.Contains("Sidebar text", result.Markdown);
    }

    [Fact]
    public void RemoveSelectors_removes_extra_elements()
    {
        var options = new ExtractOptions();
        options.RemoveSelectors.Add(".note");

        var result = Converter.ExtractMainContent(Article, options);

        Assert.DoesNotContain("Keep this note", result.Markdown);
    }

    [Fact]
    public void KeepSelectors_protects_elements_from_removal()
    {
        var options = new ExtractOptions();
        options.KeepSelectors.Add(".share-buttons");

        var result = Converter.ExtractMainContent(Article, options);

        Assert.Contains("Share", result.Markdown);
    }

    [Fact]
    public void Diagnostics_record_the_choice_and_removals()
    {
        var result = Converter.ExtractMainContent(Article, new ExtractOptions { Diagnostics = true });

        Assert.NotNull(result.Diagnostics);
        Assert.EndsWith("article", result.Diagnostics!.ContentElement);
        Assert.Contains(result.Diagnostics.Removals, r => r.Element.StartsWith("div.share-buttons", StringComparison.Ordinal));
        Assert.Contains(result.Diagnostics.Attempts, a => a.Accepted);
    }

    [Theory]
    [InlineData(Config.MarkdownFlavor.GitHub)]
    [InlineData(Config.MarkdownFlavor.CommonMark)]
    public void Links_are_clean_markdown_in_every_flavor(Config.MarkdownFlavor flavor)
    {
        const string html = """
            <html><body><article><p>Read the <a href="https://example.com/guide">full guide</a> for details, and <em>do</em> try the examples
            at the end, since they cover the cases that most people run into first.</p></article></body></html>
            """;
        var converter = new Converter(new Config { Flavor = flavor }); // CommonMarkUseHtmlInlineTags left at its default (true)

        var result = converter.ExtractMainContent(html);

        Assert.Contains("[full guide](https://example.com/guide)", result.Markdown);
        Assert.Contains("*do*", result.Markdown);
        Assert.DoesNotContain("<a ", result.Markdown);
        Assert.True(converter.Config.CommonMarkUseHtmlInlineTags); // the caller's config is untouched
    }

    [Fact]
    public void A_whitespace_only_span_keeps_the_gap_between_words()
    {
        const string html = """
            <html><body><article><p>Reload the app and the changes appear, though you may need to wait a moment to see<span class="widont">&nbsp;</span>it.</p>
            <p>A second paragraph gives the article enough ordinary prose to be chosen as the main content.</p></article></body></html>
            """;

        var result = Converter.ExtractMainContent(html);

        Assert.Contains("to see it.", result.Markdown);
    }

    [Fact]
    public void Whitespace_between_blocks_does_not_become_character_references()
    {
        const string html = """
            <html><body><article><span>
            </span><p>The first paragraph has enough words in it to count as real content for the extractor, with a comma or two.</p>
            <span>   </span><p>The second paragraph adds more words, so the article clears the minimum length the extractor looks for.</p></article></body></html>
            """;

        var result = Converter.ExtractMainContent(html);

        Assert.DoesNotContain("&#", result.Markdown);
        Assert.StartsWith("The first paragraph", result.Markdown);
    }

    [Fact]
    public void Prose_about_boilerplate_topics_is_kept_but_calls_to_action_go()
    {
        const string html = """
            <html><body><article>
            <p>The company on Thursday began removing advertisements from attorneys seeking clients harmed by their product.</p>
            <p>Lawyers across the country are now seeking new plaintiffs, hoping to bring a class action lawsuit against the firm.</p>
            <p>Thanks for reading the Example Weekly! Subscribe for free to receive new posts and support my work.</p>
            </article></body></html>
            """;

        var result = Converter.ExtractMainContent(html);

        Assert.Contains("removing advertisements", result.Markdown);
        Assert.DoesNotContain("Subscribe for free", result.Markdown);
    }

    [Fact]
    public void Output_uses_one_line_ending_throughout()
    {
        // Code blocks are rebuilt line by line; with CRLF output (the Windows default) no bare LF
        // may slip through from that or any other step.
        var crlf = new Converter(new Config
        {
            Flavor = Config.MarkdownFlavor.GitHub,
            Formatting = { OutputLineEnding = "\r\n" },
        });
        const string html = """
            <html><body><article><p>This paragraph is here so that the article has enough ordinary prose to be chosen as the main content.</p>
            <pre><code class="language-js">if (x) {
                run();
            }</code></pre>
            <p>Then a footnote<sup><a href="#footnote-1">1</a></sup>.</p>
            <div class="footnotes"><div><sup id="footnote-1">1</sup><p>The note.</p></div></div></article></body></html>
            """;

        var markdown = crlf.ExtractMainContent(html).Markdown;

        Assert.Contains("\r\n", markdown);
        Assert.DoesNotMatch("(?<!\r)\n", markdown);
    }

    [Fact]
    public void Diagnostics_are_null_by_default()
    {
        Assert.Null(Converter.ExtractMainContent(Article).Diagnostics);
    }

    [Fact]
    public void Does_not_change_the_converters_own_output()
    {
        var before = Converter.Convert(Article);
        Converter.ExtractMainContent(Article);
        Assert.Equal(before, Converter.Convert(Article));
    }

    [Fact]
    public void Pandoc_flavor_gets_front_matter_from_the_metadata()
    {
        var pandoc = new Converter(new Config { Flavor = Config.MarkdownFlavor.Pandoc });
        const string html = """
            <html><head><title>Front Matter Test</title><meta name="author" content="Alex Kim"></head>
            <body><article><p>Enough words here to make this a real article body, so that extraction keeps it, and the converter writes it out.</p>
            <p>A second paragraph, also long enough, to push the word count over the minimum the extractor expects to see.</p></article></body></html>
            """;

        var result = pandoc.ExtractMainContent(html);

        Assert.StartsWith("---", result.Markdown);
        Assert.Contains("title: Front Matter Test", result.Markdown);
        Assert.Contains("Alex Kim", result.Markdown);
    }

    [Fact]
    public void Too_little_text_falls_back_to_gentler_settings()
    {
        // Every block is short and link-heavy, so the default passes strip it all; the retry keeps it.
        const string html = """
            <html><body><div class="related">
            <h2><a href="/1">First post title here</a></h2><h2><a href="/2">Second post title here</a></h2>
            <h2><a href="/3">Third post title here</a></h2></div></body></html>
            """;

        var result = Converter.ExtractMainContent(html, new ExtractOptions { Diagnostics = true });

        Assert.Contains("First post", result.Markdown);
        Assert.True(result.Diagnostics!.Attempts.Count > 1);
    }

    [Theory]
    [InlineData("Five Caching Strategies | The Example Blog", "The Example Blog", "Five Caching Strategies")]
    [InlineData("The Example Blog | Five Caching Strategies", "The Example Blog", "Five Caching Strategies")]
    [InlineData("Coral reefs recover - Science - Example News", null, "Coral reefs recover - Science")]
    [InlineData("Why X - a deep dive into the details", null, "Why X - a deep dive into the details")]
    public void Title_drops_the_site_suffix(string title, string? site, string expected)
    {
        Assert.Equal(expected, MetadataExtractor.CleanTitle(title, site, trimShortSuffix: true));
    }

    [Fact]
    public void Headline_titles_keep_a_short_suffix_that_is_not_the_site()
    {
        Assert.Equal("Rust 2.0 - Released", MetadataExtractor.CleanTitle("Rust 2.0 - Released", "Example", trimShortSuffix: false));
    }

    [Theory]
    [InlineData("hello world", 2)]
    [InlineData("  spaced   out  words ", 3)]
    [InlineData("-- dashes -- are not words", 4)]
    [InlineData("日本語の文", 5)]
    public void Words_are_counted_including_cjk(string text, int expected)
    {
        Assert.Equal(expected, DomUtil.CountWords(text));
    }

    private const string Body =
        "<p>Some article text that is long enough to be extracted as the main content of the page, really.</p>";

    [Fact]
    public void A_title_suffix_naming_the_domain_is_trimmed()
    {
        var html = $"<html><head><meta property=\"og:title\" content=\"Obsidian (software) - Wikipedia\"></head><body><article>{Body}</article></body></html>";

        var result = Converter.ExtractMainContent(html, new ExtractOptions { BaseUrl = new Uri("https://en.wikipedia.org/wiki/Obsidian") });

        Assert.Equal("Obsidian (software)", result.Title);
    }

    [Fact]
    public void A_brand_only_og_title_gives_way_to_the_page_title()
    {
        var html = $"<html><head><meta property=\"og:site_name\" content=\"Example AI\"><meta property=\"og:title\" content=\"Example AI\"><title>A Machine That Improves Itself</title></head><body><article>{Body}</article></body></html>";

        Assert.Equal("A Machine That Improves Itself", Converter.ExtractMainContent(html).Title);
    }

    [Fact]
    public void A_brand_title_is_kept_when_nothing_better_exists()
    {
        var html = $"<html><head><meta property=\"og:site_name\" content=\"The Example Blog\"><title>The Example Blog</title></head><body><main>{Body}</main></body></html>";

        Assert.Equal("The Example Blog", Converter.ExtractMainContent(html).Title);
    }

    [Fact]
    public void Byline_and_date_text_near_the_heading_are_read()
    {
        var html = $"<html><body><article><h1>Results</h1><p class=\"meta\">By Jane Smith | March 24, 2026</p>{Body}</article></body></html>";

        var result = Converter.ExtractMainContent(html);

        Assert.Equal("Jane Smith", result.Author);
        Assert.Equal(new DateTime(2026, 3, 24), result.PublishedDate?.Date);
    }

    [Fact]
    public void The_time_near_the_heading_beats_one_in_a_sidebar()
    {
        var html = $"<html><body><aside><time datetime=\"2026-03-05\">Older post</time></aside><main><h1>News</h1><time datetime=\"2026-05-22\">May 22</time>{Body}</main></body></html>";

        Assert.Equal(new DateTime(2026, 5, 22), Converter.ExtractMainContent(html).PublishedDate?.Date);
    }

    [Fact]
    public void A_social_handle_is_only_a_last_resort_for_the_author()
    {
        var html = $"<html><head><meta name=\"twitter:creator\" content=\"@jsmith\"></head><body><article><h1>Post</h1><p class=\"byline\">Jane Smith</p>{Body}</article></body></html>";

        Assert.Equal("Jane Smith", Converter.ExtractMainContent(html).Author);
    }

    [Fact]
    public void Published_date_is_parsed()
    {
        const string html = """
            <html><head><meta property="article:published_time" content="2026-03-14T09:30:00Z"></head>
            <body><article><p>Some article text that is long enough to be extracted as the main content of the page, really.</p></article></body></html>
            """;

        var result = Converter.ExtractMainContent(html);

        Assert.Equal(new DateTimeOffset(2026, 3, 14, 9, 30, 0, TimeSpan.Zero), result.PublishedDate);
    }

    [Fact]
    public void Malformed_json_ld_is_ignored()
    {
        const string html = """
            <html><head><title>Broken Data</title><script type="application/ld+json">{ "@type": "Article", </script></head>
            <body><article><p>Body text long enough to be extracted as the main content of the page, with a comma.</p></article></body></html>
            """;

        var result = Converter.ExtractMainContent(html);

        Assert.Equal("Broken Data", result.Title);
        Assert.Single(result.SchemaOrg);
    }
}
