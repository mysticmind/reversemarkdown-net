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
