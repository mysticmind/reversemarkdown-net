using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace ReverseMarkdown.Test
{
    public class FrontMatterTests
    {
        private const string Page = """
            <html><head>
              <title>Caching: A "Practical" Guide</title>
              <meta name="author" content="Ana Lima">
              <meta name="description" content="How to cache.">
              <meta name="keywords" content="caching, http , ,performance">
              <meta name="viewport" content="width=device-width">
            </head><body><h1>Caching</h1><p>The first paragraph.</p></body></html>
            """;

        private static Converter Make(Config.MarkdownFlavor flavor, bool frontMatter = true, string newline = "\n") =>
            new(new Config
            {
                Flavor = flavor,
                FrontMatter = frontMatter,
                CommonMarkPassThroughHtmlBlocks = false,
                Formatting = { OutputLineEnding = newline },
            });

        private const string Expected =
            "---\n" +
            "title: \"Caching: A \\\"Practical\\\" Guide\"\n" +
            "author: \"Ana Lima\"\n" +
            "description: \"How to cache.\"\n" +
            "keywords:\n  - \"caching\"\n  - \"http\"\n  - \"performance\"\n" +
            "---\n\n";

        [Theory]
        [InlineData(Config.MarkdownFlavor.Default)]
        [InlineData(Config.MarkdownFlavor.GitHub)]
        [InlineData(Config.MarkdownFlavor.CommonMark)]
        [InlineData(Config.MarkdownFlavor.MultiMarkdown)]
        [InlineData(Config.MarkdownFlavor.Pandoc)]
        public void Writes_the_page_fields_as_yaml_in_every_flavor(Config.MarkdownFlavor flavor)
        {
            var markdown = Make(flavor).Convert(Page);

            Assert.StartsWith(Expected, markdown);
            // MultiMarkdown and Pandoc write it in place of their own metadata block, not as well.
            Assert.Equal(1, Count(markdown, "author"));
            Assert.DoesNotContain("viewport", markdown);
        }

        [Fact]
        public void Off_by_default()
        {
            Assert.StartsWith("# Caching", Make(Config.MarkdownFlavor.GitHub, frontMatter: false).Convert(Page));
            Assert.StartsWith("---\ntitle: Caching", Make(Config.MarkdownFlavor.Pandoc, frontMatter: false).Convert(Page));
        }

        [Fact]
        public void CommonMark_passing_the_page_through_writes_none()
        {
            // CommonMark keeps HTML blocks by default, so Convert returns this page as it came.
            var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.CommonMark, FrontMatter = true });

            Assert.Equal(Page, converter.Convert(Page));
        }

        [Fact]
        public void Page_without_fields_gets_none() =>
            Assert.Equal("Just text.", Make(Config.MarkdownFlavor.Default).Convert("<p>Just text.</p>"));

        [Fact]
        public void Entries_set_between_parse_and_render_are_written_with_their_types()
        {
            var converter = Make(Config.MarkdownFlavor.GitHub, frontMatter: false);
            var document = converter.Parse("<p>Body</p>");
            var frontMatter = document.Meta.FrontMatter;
            frontMatter.Add(new("title", "Notes"));
            frontMatter.Add(new("tags", new[] { "clippings", "caching" }));
            frontMatter.Add(new("empty", Array.Empty<string>()));
            frontMatter.Add(new("read", false));
            frontMatter.Add(new("rating", 4.5));
            frontMatter.Add(new("words", 1200));
            frontMatter.Add(new("created", new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero)));
            frontMatter.Add(new("my key", "a\nb"));
            frontMatter.Add(new("nan", double.NaN));
            frontMatter.Add(new("skipped", null));

            Assert.Equal(
                "---\n" +
                "title: \"Notes\"\n" +
                "tags:\n  - \"clippings\"\n  - \"caching\"\n" +
                "empty: []\n" +
                "read: false\n" +
                "rating: 4.5\n" +
                "words: 1200\n" +
                "created: \"2026-12-19T08:00:00.0000000+00:00\"\n" +
                "\"my key\": \"a\\nb\"\n" +
                "nan: \"NaN\"\n" +
                "---\n\n" +
                "Body",
                converter.Render(document));
        }

        [Fact]
        public void Entries_can_be_changed_after_the_page_fills_them()
        {
            var converter = Make(Config.MarkdownFlavor.GitHub);
            var document = converter.Parse(Page);
            document.Meta.FrontMatter.RemoveAt(document.Meta.FrontMatter.Count - 1);
            document.Meta.FrontMatter.Insert(0, new("date", "2026-12-20"));

            Assert.StartsWith("---\ndate: \"2026-12-20\"\ntitle: ", converter.Render(document));
            Assert.DoesNotContain("keywords", converter.Render(document));
        }

        [Fact]
        public void Only_null_entries_write_nothing()
        {
            var converter = Make(Config.MarkdownFlavor.Pandoc, frontMatter: false);
            var document = converter.Parse("<html><head><title>T</title></head><body><p>Body</p></body></html>");
            document.Meta.FrontMatter.Add(new("skipped", null));

            // Nothing to write, so Pandoc keeps its own metadata block.
            Assert.Equal("---\ntitle: T\n---\n\nBody", converter.Render(document));
        }

        [Fact]
        public void Uses_the_configured_line_ending()
        {
            var markdown = Make(Config.MarkdownFlavor.GitHub, newline: "\r\n").Convert(Page);

            Assert.StartsWith("---\r\ntitle: ", markdown);
            Assert.Contains("---\r\n\r\n# Caching", markdown);
            Assert.Contains("\"a\\nb\"", Render("a\nb"));

            static string Render(string value)
            {
                var converter = new Converter(new Config { Formatting = { OutputLineEnding = "\r\n" } });
                var document = converter.Parse("<p>x</p>");
                document.Meta.FrontMatter.Add(new("v", value));
                return converter.Render(document);
            }
        }

        [Fact]
        public void Is_written_to_a_text_writer_too()
        {
            var output = new StringWriter();

            Make(Config.MarkdownFlavor.GitHub).Convert(Page, output);

            Assert.Equal(Make(Config.MarkdownFlavor.GitHub).Convert(Page), output.ToString());
        }

        [Fact]
        public void FrontMatter_sample() =>
            Assert.Equal(
                "---\ntitle: \"Release notes\"\nkeywords:\n  - \"release\"\n  - \"changelog\"\n---\n\nWhat changed.",
                Samples.Configuration.FrontMatter().Replace("\r\n", "\n"));

        [Fact]
        public void FrontMatterFields_sample() =>
            Assert.Equal(
                "---\ntitle: \"Release notes\"\ndate: \"2026-12-20T00:00:00.0000000\"\ndraft: false\n---\n\nWhat changed.",
                Samples.Configuration.FrontMatterFields().Replace("\r\n", "\n"));

        private static int Count(string text, string value)
        {
            var count = 0;
            for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + 1, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
        }
    }
}
