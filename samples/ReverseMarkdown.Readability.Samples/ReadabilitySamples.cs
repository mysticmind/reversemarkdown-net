using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using ReverseMarkdown;
using ReverseMarkdown.Readability;

namespace Samples;

/// <summary>
/// Worked examples for ReverseMarkdown.Readability. Each region is a documentation snippet; the
/// Readability test project asserts every result, so the docs cannot drift from the code.
/// </summary>
public static class ReadabilitySamples
{
    // A blog post with the usual page furniture around the article.
    public const string Page = """
        <html lang="en">
        <head>
          <title>Five Caching Strategies | The Example Blog</title>
          <meta property="og:site_name" content="The Example Blog">
          <meta name="author" content="Priya Raman">
          <meta property="article:published_time" content="2026-03-14T09:30:00Z">
          <meta name="description" content="A practical tour of five caching strategies.">
        </head>
        <body>
          <nav><a href="/">Home</a> <a href="/archive">Archive</a> <a href="/about">About</a></nav>
          <article>
            <h1>Five Caching Strategies</h1>
            <div class="share-bar"><a href="/share/x">Share</a> <a href="/share/y">Post</a></div>
            <p>Caching is the cheapest performance win most applications never fully use.
               Done well, it cuts latency and makes traffic spikes boring.</p>
            <h2>Cache-aside</h2>
            <p>The application checks the cache first, and on a miss it reads from the
               <a href="/glossary/database">database</a> and writes the result back.</p>
          </article>
          <aside class="sidebar"><h3>Popular</h3><a href="/a">Post A</a> <a href="/b">Post B</a></aside>
          <footer>&copy; 2026 The Example Blog. All rights reserved.</footer>
        </body>
        </html>
        """;

    public static string Extract()
    {
        var html = Page;

        #region sample_readability_extract
        var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.GitHub });

        MainContent article = converter.ExtractMainContent(html, new ExtractOptions
        {
            BaseUrl = new Uri("https://blog.example.com/posts/caching"), // resolves relative links
        });

        var markdown = article.Markdown;
        // Caching is the cheapest performance win most applications never fully use. Done well, it cuts latency and makes traffic spikes boring.
        //
        // ## Cache-aside
        //
        // The application checks the cache first, and on a miss it reads from the [database](https://blog.example.com/glossary/database) and writes the result back.
        #endregion
        return markdown;
    }

    public static string Metadata()
    {
        var html = Page;
        var converter = new Converter();

        #region sample_readability_metadata
        var article = converter.ExtractMainContent(html);

        var summary = $"{article.Title} | {article.Author} | {article.SiteName} | " +
                      $"{article.PublishedDate:yyyy-MM-dd} | {article.Language} | {article.WordCount} words";
        // Five Caching Strategies | Priya Raman | The Example Blog | 2026-03-14 | en | 42 words
        #endregion
        return summary;
    }

    public static string ContentSelector()
    {
        var html = Page;
        var converter = new Converter();

        #region sample_readability_contentselector
        // The escape hatch for a page the heuristics get wrong: name the content element.
        var article = converter.ExtractMainContent(html, new ExtractOptions { ContentSelector = "aside.sidebar" });

        var result = $"{article.Source}: {article.Markdown}";
        // ContentSelector: ### Popular
        //
        // [Post A](/a) [Post B](/b)
        #endregion
        return result;
    }

    public static string RemoveAndKeep()
    {
        var html = Page;
        var converter = new Converter();

        #region sample_readability_removekeep
        var options = new ExtractOptions();
        options.RemoveSelectors.Add("h2");        // also remove these
        options.KeepSelectors.Add(".share-bar");  // never remove these

        var markdown = converter.ExtractMainContent(html, options).Markdown;
        // [Share](/share/x) [Post](/share/y)
        //
        // Caching is the cheapest performance win most applications never fully use. Done well, it cuts latency and makes traffic spikes boring.
        //
        // The application checks the cache first, and on a miss it reads from the [database](/glossary/database) and writes the result back.
        #endregion
        return markdown;
    }

    public static string Diagnostics()
    {
        var html = Page;
        var converter = new Converter();

        #region sample_readability_diagnostics
        var article = converter.ExtractMainContent(html, new ExtractOptions { Diagnostics = true });

        var report = article.Diagnostics!.ContentElement + "\n" +
                     string.Join("\n", article.Diagnostics.Removals.Select(r => r.ToString()));
        // html > body > article
        // [partial] div.share-bar (share): Share Post
        // [title] h1 (repeats the page title): Five Caching Strategies
        #endregion
        return report;
    }

    public static string FrontMatter()
    {
        var html = Page;

        #region sample_readability_frontmatter
        // Flavors that write front matter (Pandoc, MultiMarkdown) get the page's metadata.
        var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.Pandoc });

        var markdown = converter.ExtractMainContent(html).Markdown;
        // ---
        // title: Five Caching Strategies
        // author: Priya Raman
        // date: 2026-03-14T09:30:00Z
        // description: A practical tour of five caching strategies.
        // ---
        //
        // Caching is the cheapest performance win most applications never fully use. Done well, it cuts latency and makes traffic spikes boring.
        // ...
        #endregion
        return markdown;
    }

    // Fetching takes an HttpClient so the sample runs offline in tests, against a fake handler.
    public static async Task<MainContent> FetchAndExtract(HttpClient http)
    {
        #region sample_readability_fetch
        var url = "https://blog.example.com/posts/caching";
        var html = await http.GetStringAsync(url);

        var article = new Converter().ExtractMainContent(html, new ExtractOptions
        {
            BaseUrl = new Uri(url), // the page's own URL, to resolve its relative links and images
        });
        #endregion
        return article;
    }

    public static HttpClient CreateProxyClient()
    {
        #region sample_readability_fetch_proxy
        var http = new HttpClient(new HttpClientHandler
        {
            Proxy = new WebProxy("http://proxy.example.com:8080")
            {
                Credentials = new NetworkCredential("user", "password"),
            },
            UseProxy = true,
            AutomaticDecompression = DecompressionMethods.All,
        });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MyApp/1.0 (+https://example.com/bot)");
        #endregion
        return http;
    }
}
