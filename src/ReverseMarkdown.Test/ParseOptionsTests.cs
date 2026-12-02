using System;

namespace ReverseMarkdown.Test;

public class ParseOptionsTests
{
    private const string Html = "<p>See <a href=\"https://example.com/a\">the docs</a> and <em>this</em>.</p>";

    [Theory]
    [InlineData(Config.MarkdownFlavor.GitHub)]
    [InlineData(Config.MarkdownFlavor.CommonMark)]
    public void MarkdownInline_writes_inline_elements_as_markdown_in_commonmark_flavors(Config.MarkdownFlavor flavor)
    {
        var converter = new Converter(new Config { Flavor = flavor });

        var markdown = converter.Render(converter.Parse(Html, new ParseOptions { MarkdownInline = true }));

        Assert.Equal("See [the docs](https://example.com/a) and *this*.", markdown.Trim());
    }

    [Theory]
    [InlineData(Config.MarkdownFlavor.GitHub, "E = mc<sup>2</sup>, H<sub>2</sub>O, <kbd>Ctrl</kbd> and ~~old~~")]
    [InlineData(Config.MarkdownFlavor.CommonMark, "E = mc<sup>2</sup>, H<sub>2</sub>O, <kbd>Ctrl</kbd> and <del>old</del>")]
    public void MarkdownInline_keeps_tags_without_a_markdown_form_as_html(Config.MarkdownFlavor flavor, string expected)
    {
        var converter = new Converter(new Config { Flavor = flavor });
        const string html = "<p>E = mc<sup>2</sup>, H<sub>2</sub>O, <kbd>Ctrl</kbd> and <del>old</del></p>";

        var markdown = converter.Render(converter.Parse(html, new ParseOptions { MarkdownInline = true }));

        Assert.Equal(expected, markdown.Trim());
    }

    [Fact]
    public void MarkdownInline_drops_spans_without_meaning()
    {
        var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.GitHub });

        var markdown = converter.Render(converter.Parse("<p>a <span>b</span> c</p>", new ParseOptions { MarkdownInline = true }));

        Assert.Equal("a b c", markdown.Trim());
    }

    [Fact]
    public void Default_options_keep_the_configured_raw_html_behavior()
    {
        var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.GitHub });

        var withOptions = converter.Render(converter.Parse(Html, new ParseOptions()));

        Assert.Equal(converter.Render(converter.Parse(Html)), withOptions);
        Assert.Contains("<a href=", withOptions);
    }

    [Fact]
    public void Options_apply_to_one_call_only()
    {
        var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.GitHub });
        converter.Parse(Html, new ParseOptions { MarkdownInline = true });

        Assert.True(converter.Config.CommonMarkUseHtmlInlineTags);
        Assert.Contains("<a href=", converter.Render(converter.Parse(Html)));
    }

    [Fact]
    public void Null_options_throw()
    {
        Assert.Throws<ArgumentNullException>(() => new Converter().Parse(Html, null!));
    }
}
