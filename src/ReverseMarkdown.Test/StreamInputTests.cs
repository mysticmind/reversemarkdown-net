using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ReverseMarkdown.Test
{
    public class StreamInputTests
    {
        static StreamInputTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        private static Converter NewConverter() => new(new Config { Formatting = { OutputLineEnding = "\n" } });

        private static MemoryStream Bytes(string html, Encoding encoding, bool bom = false)
        {
            var preamble = bom ? encoding.GetPreamble() : [];
            var body = encoding.GetBytes(html);
            var bytes = new byte[preamble.Length + body.Length];
            preamble.CopyTo(bytes, 0);
            body.CopyTo(bytes, preamble.Length);
            return new MemoryStream(bytes);
        }

        [Fact]
        public void Matches_the_string_conversion()
        {
            const string html = "<h1>Café</h1><p>Some <em>text</em> and a <a href=\"/x\">link</a>.</p>";

            Assert.Equal(NewConverter().Convert(html), NewConverter().Convert(Bytes(html, Encoding.UTF8)));
        }

        [Fact]
        public void Undeclared_encoding_is_read_as_utf8() =>
            Assert.Equal("Café – naïve", NewConverter().Convert(Bytes("<p>Café – naïve</p>", Encoding.UTF8)));

        [Fact]
        public void Byte_order_mark_sets_the_encoding() =>
            Assert.Equal("Café", NewConverter().Convert(Bytes("<p>Café</p>", Encoding.Unicode, bom: true)));

        [Fact]
        public void Meta_charset_sets_the_encoding()
        {
            var html = "<html><head><meta charset=\"windows-1252\"></head><body><p>Café “quoted”</p></body></html>";

            Assert.Equal("Café “quoted”", NewConverter().Convert(Bytes(html, Encoding.GetEncoding(1252))));
        }

        [Fact]
        public void Http_equiv_content_type_sets_the_encoding()
        {
            var html = "<html><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=iso-8859-1\">" +
                       "</head><body><p>Ångström</p></body></html>";

            Assert.Equal("Ångström", NewConverter().Convert(Bytes(html, Encoding.GetEncoding("iso-8859-1"))));
        }

        [Fact]
        public async Task Async_matches_the_synchronous_conversion()
        {
            var html = "<html><head><meta charset=\"windows-1252\"></head><body><h2>Café</h2></body></html>";

            var markdown = await NewConverter().ConvertAsync(Bytes(html, Encoding.GetEncoding(1252)));

            Assert.Equal("## Café", markdown);
        }

        [Fact]
        public async Task Async_honours_cancellation()
        {
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => NewConverter().ConvertAsync(Bytes("<p>x</p>", Encoding.UTF8), cancelled.Token));
        }

        [Fact]
        public void Text_preprocessing_steps_see_the_decoded_html()
        {
            var config = new Config { Formatting = { OutputLineEnding = "\n" } };
            config.Preprocess.AddText("fix", html => html.Replace("Cafe", "Café"));

            Assert.Equal("Café", new Converter(config).Convert(Bytes("<p>Cafe</p>", Encoding.UTF8)));
        }

        [Fact]
        public void Parse_reads_the_stream_and_keeps_metadata()
        {
            var html = "<html><head><title>Notes</title></head><body><p>Body</p></body></html>";
            var converter = NewConverter();

            var document = converter.Parse(Bytes(html, Encoding.UTF8));

            Assert.Equal("Body", converter.Render(document));
            Assert.Contains(document.Meta.Metadata, pair => pair.Key == "title" && pair.Value == "Notes");
        }

        [Fact]
        public void Parse_with_options_reads_the_stream()
        {
            var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.CommonMark, Formatting = { OutputLineEnding = "\n" } });

            var document = converter.Parse(Bytes("<p>An <em>idea</em></p>", Encoding.UTF8), new ParseOptions { MarkdownInline = true });

            Assert.Equal("An *idea*", converter.Render(document));
        }

        [Fact]
        public void Stream_is_left_open()
        {
            var stream = Bytes("<p>x</p>", Encoding.UTF8);

            NewConverter().Convert(stream);

            Assert.True(stream.CanRead);
        }

        [Fact]
        public void Null_or_unreadable_streams_are_rejected()
        {
            var closed = new MemoryStream();
            closed.Dispose();

            Assert.Throws<ArgumentNullException>(() => NewConverter().Convert((Stream)null!));
            Assert.Throws<ArgumentException>(() => NewConverter().Convert(closed));
        }
    }
}
