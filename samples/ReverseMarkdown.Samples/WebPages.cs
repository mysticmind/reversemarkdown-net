using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using ReverseMarkdown;

namespace Samples;

// Converting pages fetched from the web. The fetch sample takes an HttpClient so the test project
// can run it offline against a fake handler and assert the result.
public static class WebPages
{
    public static async Task<string> ConvertWebPage(HttpClient http)
    {
        #region sample_convert_webpage
        var url = "https://blog.example.com/posts/caching";
        var html = await http.GetStringAsync(url);

        var config = new Config();
        config.Preprocess
            .StandardizeMath()          // before RemoveScripts: MathJax keeps its source in scripts
            .StandardizeCodeBlocks()
            .StandardizeFootnotes()
            .RemoveScripts()
            .ResolveRelativeUrls(url);  // links and images keep working outside the page

        var markdown = new Converter(config).Convert(html);
        #endregion
        return markdown;
    }

    public static HttpClient CreateHttpClient()
    {
        #region sample_http_client_proxy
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
