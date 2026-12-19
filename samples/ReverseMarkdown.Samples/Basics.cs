using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ReverseMarkdown;
using MarkdownFlavor = ReverseMarkdown.Config.MarkdownFlavor;

namespace Samples;

// Snippets referenced from the docs. Regions are extracted by
// @radarleaf/markdown-it-region-snippets; using directives above stay out of the snippets.
public static class Basics
{
    public static void BasicUsage()
    {
        #region sample_basic_usage
        var converter = new Converter();

        string html = "This a sample <strong>paragraph</strong> from " +
                      "<a href=\"http://test.com\">my site</a>";

        string result = converter.Convert(html);
        // This a sample **paragraph** from [my site](http://test.com)
        #endregion
    }

    public static void WithConfig()
    {
        #region sample_with_config
        var config = new Config
        {
            // generate GitHub flavoured markdown (br, pre -> fenced code, task lists)
            GithubFlavored = true,
            // include unknown tags completely in the result (the default)
            Tags = { Unknown = Config.UnknownTagsOption.PassThrough },
            // ignore all comments
            Formatting = { RemoveComments = true },
            // collapse a link to plain text when text and href match
            Links = { SmartHref = true },
        };

        var converter = new Converter(config);
        #endregion
    }

    public static string ReadFromStream()
    {
        #region sample_read_from_stream
        var converter = new Converter();

        // The encoding comes from the page itself: byte order mark, then <meta charset>.
        using var file = File.OpenRead("page.html");
        var markdown = converter.Convert(file);
        #endregion
        return markdown;
    }

    public static async Task<string> ReadFromHttp(HttpClient http, Uri url)
    {
        #region sample_read_from_http
        var converter = new Converter();

        using var body = await http.GetStreamAsync(url);
        var markdown = await converter.ConvertAsync(body);
        #endregion
        return markdown;
    }

    public static void StreamToWriter(string html)
    {
        #region sample_stream_to_writer
        var converter = new Converter();

        // Renders straight into the writer: the Markdown is never held as one string.
        using var file = new StreamWriter("page.md");
        converter.Convert(html, file);
        #endregion
    }

    public static void RenderToWriter(string html, TextWriter output)
    {
        #region sample_render_to_writer
        var converter = new Converter();

        var document = converter.Parse(html);
        converter.Render(document, output);
        #endregion
    }

    public static async Task ConvertAsync(string html, Stream responseBody, CancellationToken cancellationToken)
    {
        #region sample_convert_async
        var converter = new Converter();

        // For a stream that disallows synchronous writes, such as an ASP.NET Core response body.
        // leaveOpen: the stream belongs to the caller; disposing the writer flushes it asynchronously.
        await using var writer = new StreamWriter(responseBody, leaveOpen: true);
        await converter.ConvertAsync(html, writer, cancellationToken);
        #endregion
    }
}
