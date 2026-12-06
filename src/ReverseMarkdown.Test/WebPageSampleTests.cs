#nullable enable
using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Samples;
using Xunit;

namespace ReverseMarkdown.Test
{
    // Asserts the web-page samples shown in Getting Started, offline: a fake handler serves the page.
    public class WebPageSampleTests
    {
        private const string Page =
            "<html><body><h1>Five Caching Strategies</h1>" +
            "<p>Read the <a href=\"/glossary/cache\">glossary</a> first.</p>" +
            "<script>track()</script>" +
            "<div class=\"highlight\"><pre><span class=\"lineno\">1</span>cache.Get(key);</pre></div>" +
            "</body></html>";

        private sealed class PageHandler : HttpMessageHandler
        {
            public Uri? RequestedUrl { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestedUrl = request.RequestUri;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Page, Encoding.UTF8, "text/html"),
                });
            }
        }

        [Fact]
        public async Task ConvertWebPage_fetches_cleans_and_resolves_links()
        {
            var handler = new PageHandler();

            var markdown = (await WebPages.ConvertWebPage(new HttpClient(handler))).Replace("\r\n", "\n");

            Assert.Equal("https://blog.example.com/posts/caching", handler.RequestedUrl!.AbsoluteUri);
            Assert.Contains("# Five Caching Strategies", markdown);
            Assert.Contains("[glossary](https://blog.example.com/glossary/cache)", markdown);
            Assert.Contains("```\ncache.Get(key);\n```", markdown);
            Assert.DoesNotContain("track()", markdown);
        }

        [Fact]
        public void CreateHttpClient_identifies_the_client()
        {
            using var http = WebPages.CreateHttpClient();

            Assert.Contains("MyApp/1.0", http.DefaultRequestHeaders.UserAgent.ToString());
        }
    }
}
