using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using ReverseMarkdown.Readability;

namespace ReverseMarkdown.Readability.Test;

// Golden-file tests over the fixture corpus in Fixtures/.
//
// Each <name>.html is a page. An optional first-line comment <!-- {"url":"..."} --> gives the URL
// the page was served from. Its expected output is <name>.md: a metadata preamble followed by the
// extracted Markdown. A missing expected file is written from the current output and the test
// fails, so new fixtures get a baseline to review rather than passing silently.
//
// File names are prefixed by what they cover: general--, metadata--, hidden--, listing--,
// content-patterns--, images--, and issues--<number>-- for regressions.
public class FixtureTests
{
    public static IEnumerable<object[]> Fixtures() =>
        Directory.GetFiles(FixturesDirectory(), "*.html")
            .Select(path => new object[] { Path.GetFileNameWithoutExtension(path) })
            .OrderBy(f => (string)f[0], StringComparer.Ordinal);

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Fixture(string name)
    {
        var htmlPath = Path.Combine(FixturesDirectory(), name + ".html");
        var expectedPath = Path.Combine(FixturesDirectory(), name + ".md");
        var html = File.ReadAllText(htmlPath);

        var options = new ExtractOptions();
        var url = Regex.Match(html, "^\\s*<!--\\s*\\{\\s*\"url\"\\s*:\\s*\"([^\"]+)\"");
        if (url.Success)
        {
            options.BaseUrl = new Uri(url.Groups[1].Value);
        }

        var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.GitHub });
        var actual = Render(converter.ExtractMainContent(html, options));

        if (!File.Exists(expectedPath))
        {
            File.WriteAllText(expectedPath, actual);
            Assert.Fail($"No expected output for {name}; wrote {expectedPath} from the current output. Review it and rerun.");
        }

        var expected = File.ReadAllText(expectedPath).ReplaceLineEndings("\n");
        Assert.Equal(expected, actual);
    }

    private static string Render(MainContent content)
    {
        var builder = new StringBuilder();
        builder.Append("---\n");
        void Field(string key, object? value)
        {
            if (value is not null)
            {
                builder.Append(key).Append(": ").Append(value).Append('\n');
            }
        }

        Field("title", content.Title);
        Field("author", content.Author);
        Field("site", content.SiteName);
        Field("published", content.Published);
        Field("language", content.Language);
        Field("description", content.Description);
        Field("image", content.Image);
        Field("domain", content.Domain);
        Field("source", content.Source);
        Field("words", content.WordCount);
        builder.Append("---\n\n");
        builder.Append(content.Markdown.ReplaceLineEndings("\n").TrimEnd()).Append('\n');
        return builder.ToString();
    }

    private static string FixturesDirectory([CallerFilePath] string sourceFile = "") =>
        Path.Combine(Path.GetDirectoryName(sourceFile)!, "Fixtures");
}
