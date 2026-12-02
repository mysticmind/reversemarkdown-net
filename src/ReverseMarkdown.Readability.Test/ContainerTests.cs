namespace ReverseMarkdown.Readability.Test;

public class ContainerTests
{
    private static readonly Converter GitHub = new(new Config { Flavor = Config.MarkdownFlavor.GitHub });

    private const string Prose =
        "This paragraph is ordinary article prose, long enough and punctuated, so the extractor treats it as real content.";

    [Fact]
    public void A_container_named_for_the_article_body_wins_inside_main()
    {
        var html = $"""
            <html><body><main>
            <div class="sidebar"><a href="/a">Contents</a> <a href="/b">Share</a></div>
            <div class="js-article-content"><p>{Prose}</p><p>{Prose}</p><p>{Prose}</p></div>
            <div class="legal-disclaimer"><p>Views expressed here are those of the individuals quoted and are not investment advice of any kind whatsoever, and past performance is not a guarantee of future results for anyone.</p></div>
            </main></body></html>
            """;

        var result = GitHub.ExtractMainContent(html, new ExtractOptions { Diagnostics = true });

        Assert.EndsWith("div.js-article-content", result.Diagnostics!.ContentElement);
        Assert.DoesNotContain("investment advice", result.Markdown);
    }

    [Fact]
    public void Narrowing_does_not_leave_real_prose_behind()
    {
        var html = $"""
            <html><body><main><article>
            <div class="articleAbstract"><p>{Prose} The abstract summarizes the study in a few sentences for readers.</p></div>
            <div class="articleBody"><p>{Prose}</p><p>{Prose}</p><p>{Prose}</p></div>
            </article></main></body></html>
            """;

        var result = GitHub.ExtractMainContent(html);

        Assert.Contains("The abstract summarizes", result.Markdown);
    }

    [Fact]
    public void Heading_tied_class_names_are_not_clutter()
    {
        var html = $"""
            <html><body><main><article>
            <section class="chapter h1-related"><h2>Methods</h2><p class="h2-related">Use these methods to work with the API.</p><p>{Prose}</p></section>
            </article></main></body></html>
            """;

        var result = GitHub.ExtractMainContent(html);

        Assert.Contains("Use these methods", result.Markdown);
    }

    [Fact]
    public void Heading_permalink_icons_are_removed()
    {
        var html = $"""
            <html><body><article><h2 id="setup">Setup <a class="permalink" href="#setup"><svg viewBox="0 0 1 1"><path d="M0 0"></path></svg></a></h2>
            <p>{Prose}</p><p>{Prose}</p></article></body></html>
            """;

        var result = GitHub.ExtractMainContent(html);

        Assert.Contains("## Setup", result.Markdown);
        Assert.DoesNotContain("svg", result.Markdown);
        Assert.DoesNotContain("(#setup)", result.Markdown);
    }

    [Fact]
    public void Source_indentation_does_not_become_tab_entities()
    {
        var html = $"""
            <html><body><article>
            			<h2>
            						Methods
            			</h2>
            <p>{Prose}</p><p>{Prose}</p></article></body></html>
            """;

        var result = GitHub.ExtractMainContent(html);

        Assert.Contains("## Methods", result.Markdown);
        Assert.DoesNotContain("&#", result.Markdown);
    }

    [Fact]
    public void Author_block_before_the_article_is_removed()
    {
        var html = $"""
            <html><head><title>Example Article</title></head><body><main><h1>Example Article</h1>
            <section class="front"><p class="date">07 April 2026</p>
            <div class="author"><address><a href="https://example.org" rel="author">Jane Doe</a></address>
            <div class="bio"><p>I write about distributed systems and storage, and I like to share what I learn along the way.</p></div></div></section>
            <section><p>{Prose}</p><p>{Prose}</p><p>{Prose}</p></section>
            </main></body></html>
            """;

        var result = GitHub.ExtractMainContent(html);

        Assert.DoesNotContain("Jane Doe", result.Markdown);
        Assert.DoesNotContain("distributed systems", result.Markdown);
        Assert.StartsWith("This paragraph is ordinary article prose", result.Markdown);
    }

    [Fact]
    public void Listing_cards_keep_their_link_on_the_heading()
    {
        var card = "<a href=\"/posts/{0}\"><h3>Post number {0}</h3><p>A summary of post {0} that tells readers what they will find inside it.</p></a>";
        var html = "<html><body><main><h1>Blog</h1><section>" +
                   string.Join("", Enumerable.Range(1, 4).Select(i => string.Format(card, i))) +
                   "</section></main></body></html>";

        var result = GitHub.ExtractMainContent(html, new ExtractOptions { BaseUrl = new Uri("https://example.com/blog") });

        Assert.Contains("### [Post number 1](https://example.com/posts/1)", result.Markdown);
        Assert.Contains("A summary of post 4", result.Markdown);
    }

    [Fact]
    public void Page_builder_sections_are_gathered_into_one_article()
    {
        var section = "<div class=\"elementor-element e-con\"><div class=\"elementor-widget-container\"><p>{0} {1}</p></div></div>";
        var html = "<html><body><div class=\"elementor-7833\">" +
                   string.Format(section, "Section one opens the guide.", Prose) +
                   string.Format(section, "Section two covers the details.", Prose + " " + Prose) +
                   string.Format(section, "Section three wraps it up.", Prose) +
                   "</div></body></html>";

        var result = GitHub.ExtractMainContent(html);

        Assert.Contains("Section one opens", result.Markdown);
        Assert.Contains("Section three wraps", result.Markdown);
    }
}
