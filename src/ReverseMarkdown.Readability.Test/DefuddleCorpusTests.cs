using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ReverseMarkdown.Readability.Test;

// Ratchet tests over Defuddle's fixture corpus (see DefuddleCorpus/README.md). Each fixture's
// content score and metadata matches are compared with baseline.json, and any drop fails the test.
// Set REVERSEMARKDOWN_UPDATE_BASELINE=1 to rewrite the baseline from the current results.
public class DefuddleCorpusTests
{
    private const double Tolerance = 0.001;
    private static readonly string CorpusDirectory = Corpus();
    private static readonly string BaselinePath = Path.Combine(CorpusDirectory, "baseline.json");
    private static readonly bool Update = Environment.GetEnvironmentVariable("REVERSEMARKDOWN_UPDATE_BASELINE") == "1";
    private static readonly Lazy<JsonObject> Baseline = new(() =>
        File.Exists(BaselinePath) ? JsonNode.Parse(File.ReadAllText(BaselinePath))!.AsObject() : new JsonObject());
    private static readonly Dictionary<string, Score> Results = new();
    private static readonly object Gate = new();

    public static IEnumerable<object[]> Fixtures() =>
        Directory.GetFiles(Path.Combine(CorpusDirectory, "fixtures"), "*.html")
            .Select(p => Path.GetFileNameWithoutExtension(p))
            .OrderBy(n => n, StringComparer.Ordinal)
            .Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void DefuddleCorpus(string name)
    {
        var score = Run(name);

        if (Update)
        {
            lock (Gate)
            {
                Results[name] = score;
                WriteBaseline();
            }

            return;
        }

        var baseline = Baseline.Value[name];
        Assert.True(baseline is not null,
            $"{name} has no baseline. Run with REVERSEMARKDOWN_UPDATE_BASELINE=1 and review baseline.json.");

        var expectedF1 = baseline!["f1"]!.GetValue<double>();
        Assert.True(score.F1 >= expectedF1 - Tolerance,
            $"{name}: content F1 dropped from {expectedF1:F3} to {score.F1:F3} (precision {score.Precision:F3}, recall {score.Recall:F3}).");

        foreach (var (field, matches) in score.Metadata)
        {
            if (baseline[field]?.GetValue<bool>() == true)
            {
                Assert.True(matches, $"{name}: {field} used to match Defuddle's and no longer does.");
            }
        }
    }

    private sealed record Score(double Precision, double Recall, double F1, Dictionary<string, bool> Metadata);

    private static Score Run(string name)
    {
        var html = File.ReadAllText(Path.Combine(CorpusDirectory, "fixtures", name + ".html"));
        var (meta, expectedMarkdown) = SplitExpected(File.ReadAllText(Path.Combine(CorpusDirectory, "expected", name + ".md")));

        var options = new ExtractOptions();
        var url = Regex.Match(html, "^\\s*<!--\\s*\\{\\s*\"url\"\\s*:\\s*\"([^\"]+)\"");
        if (url.Success && Uri.TryCreate(url.Groups[1].Value, UriKind.Absolute, out var baseUrl))
        {
            options.BaseUrl = baseUrl;
        }

        var result = new Converter(new Config { Flavor = Config.MarkdownFlavor.GitHub }).ExtractMainContent(html, options);

        var ours = Words(result.Markdown);
        var theirs = Words(expectedMarkdown);
        var overlap = ours.Sum(kv => theirs.TryGetValue(kv.Key, out var c) ? Math.Min(c, kv.Value) : 0);
        int oursTotal = ours.Values.Sum(), theirsTotal = theirs.Values.Sum();
        var precision = oursTotal == 0 ? (theirsTotal == 0 ? 1 : 0) : (double)overlap / oursTotal;
        var recall = theirsTotal == 0 ? 1 : (double)overlap / theirsTotal;
        var f1 = precision + recall == 0 ? 0 : 2 * precision * recall / (precision + recall);

        var metadata = new Dictionary<string, bool>();
        void Compare(string field, string? value, Func<string, string> normalize)
        {
            if (meta.TryGetValue(field, out var expected) && !string.IsNullOrWhiteSpace(expected))
            {
                metadata[field] = normalize(expected) == normalize(value ?? "");
            }
        }

        Compare("title", result.Title, Normalize);
        Compare("author", result.Author, Normalize);
        Compare("published", result.Published, DateOnly);
        return new Score(Math.Round(precision, 3), Math.Round(recall, 3), Math.Floor(f1 * 1000) / 1000, metadata);
    }

    private static (Dictionary<string, string> Meta, string Markdown) SplitExpected(string text)
    {
        var meta = new Dictionary<string, string>();
        var match = Regex.Match(text, "^```json\\s*\\n(.*?)\\n```\\s*\\n?", RegexOptions.Singleline);
        if (!match.Success)
        {
            return (meta, text);
        }

        using var document = JsonDocument.Parse(match.Groups[1].Value);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                meta[property.Name] = property.Value.GetString()!;
            }
        }

        return (meta, text[match.Length..]);
    }

    // The words of the visible text: link and image targets, HTML tags, bare URLs and Markdown
    // punctuation are dropped, so formatting differences between converters do not count.
    private static Dictionary<string, int> Words(string markdown)
    {
        markdown = Regex.Replace(markdown, @"\]\([^)]*\)", "] ");
        markdown = Regex.Replace(markdown, @"<[^>]+>", " ");
        markdown = Regex.Replace(markdown, @"https?://\S+", " ");
        var counts = new Dictionary<string, int>();
        foreach (Match word in Regex.Matches(markdown.ToLowerInvariant(), @"[\p{L}\p{N}]+"))
        {
            counts[word.Value] = counts.TryGetValue(word.Value, out var c) ? c + 1 : 1;
        }

        return counts;
    }

    private static string Normalize(string value) => Regex.Replace(value.Trim().ToLowerInvariant(), @"\s+", " ");

    private static string DateOnly(string value) =>
        DateTimeOffset.TryParse(value, out var date) ? date.ToString("yyyy-MM-dd") : Normalize(value);

    private static void WriteBaseline()
    {
        var root = new JsonObject();
        foreach (var (name, score) in Results.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            var entry = new JsonObject { ["f1"] = score.F1, ["precision"] = score.Precision, ["recall"] = score.Recall };
            foreach (var (field, matches) in score.Metadata.OrderBy(m => m.Key, StringComparer.Ordinal))
            {
                entry[field] = matches;
            }

            root[name] = entry;
        }

        File.WriteAllText(BaselinePath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

    private static string Corpus([CallerFilePath] string sourceFile = "") =>
        Path.Combine(Path.GetDirectoryName(sourceFile)!, "DefuddleCorpus");
}
