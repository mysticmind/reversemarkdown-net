using System.Reflection;
using Samples;

namespace ReverseMarkdown.Readability.Test;

// Asserts the output every Readability documentation sample claims in its trailing comment. The
// samples are what the docs render (via region snippets), so these keep the docs truthful.
public class SampleTests
{
    private static string Norm(string s) => s.Replace("\r\n", "\n").Trim();

    private const string Body =
        "Caching is the cheapest performance win most applications never fully use. Done well, it cuts latency and makes traffic spikes boring.";

    [Fact]
    public void Extract_sample() => Assert.Equal(
        Body + "\n\n## Cache-aside\n\nThe application checks the cache first, and on a miss it reads from the " +
        "[database](https://blog.example.com/glossary/database) and writes the result back.",
        Norm(ReadabilitySamples.Extract()));

    [Fact]
    public void Metadata_sample() => Assert.Equal(
        "Five Caching Strategies | Priya Raman | The Example Blog | 2026-03-14 | en | 42 words",
        Norm(ReadabilitySamples.Metadata()));

    [Fact]
    public void ContentSelector_sample() => Assert.Equal(
        "ContentSelector: ### Popular\n\n[Post A](/a) [Post B](/b)", Norm(ReadabilitySamples.ContentSelector()));

    [Fact]
    public void RemoveAndKeep_sample() => Assert.Equal(
        "[Share](/share/x) [Post](/share/y)\n\n" + Body + "\n\nThe application checks the cache first, and on a miss it reads from the " +
        "[database](/glossary/database) and writes the result back.",
        Norm(ReadabilitySamples.RemoveAndKeep()));

    [Fact]
    public void Diagnostics_sample() => Assert.Equal(
        "html > body > article\n[partial] div.share-bar (share): Share Post\n[title] h1 (repeats the page title): Five Caching Strategies",
        Norm(ReadabilitySamples.Diagnostics()));

    [Fact]
    public void FrontMatter_sample() => Assert.StartsWith(
        "---\ntitle: Five Caching Strategies\nauthor: Priya Raman\ndate: 2026-03-14T09:30:00Z\n" +
        "description: A practical tour of five caching strategies.\n---\n\n" + Body,
        Norm(ReadabilitySamples.FrontMatter()));

    // Serves the sample page for any request, so the fetch sample runs without a network.
    private sealed class PageHandler : HttpMessageHandler
    {
        public Uri? RequestedUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUrl = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(ReadabilitySamples.Page, System.Text.Encoding.UTF8, "text/html"),
            });
        }
    }

    [Fact]
    public async Task FetchAndExtract_fetches_the_page_and_resolves_links_against_it()
    {
        var handler = new PageHandler();

        var article = await ReadabilitySamples.FetchAndExtract(new HttpClient(handler));

        Assert.Equal("https://blog.example.com/posts/caching", handler.RequestedUrl!.AbsoluteUri);
        Assert.Equal("Five Caching Strategies", article.Title);
        Assert.Contains("[database](https://blog.example.com/glossary/database)", article.Markdown);
    }

    [Fact]
    public void CreateProxyClient_uses_the_proxy()
    {
        using var http = ReadabilitySamples.CreateProxyClient();

        Assert.Contains("MyApp/1.0", http.DefaultRequestHeaders.UserAgent.ToString());
    }

    [Fact]
    public void Every_sample_is_asserted()
    {
        // A sample added without an assertion here would ship an unverified output to the docs.
        var samples = typeof(ReadabilitySamples).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.ReturnType == typeof(string) && m.GetParameters().Length == 0)
            .Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal);
        var asserted = typeof(SampleTests).GetMethods()
            .Where(m => m.Name.EndsWith("_sample", StringComparison.Ordinal))
            .Select(m => m.Name[..^"_sample".Length]).OrderBy(n => n, StringComparer.Ordinal);

        Assert.Equal(samples, asserted);
    }
}
