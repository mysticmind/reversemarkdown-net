# ![](https://raw.githubusercontent.com/mysticmind/reversemarkdown-net/master/assets/logo-48.png) ReverseMarkdown

[![Build status](https://github.com/mysticmind/reversemarkdown-net/actions/workflows/ci.yaml/badge.svg)](https://github.com/mysticmind/reversemarkdown-net/actions/workflows/ci.yaml) [![NuGet Version](https://badgen.net/nuget/v/reversemarkdown)](https://www.nuget.org/packages/ReverseMarkdown/) [![Docs](https://img.shields.io/badge/docs-vitepress-brightgreen)](https://mysticmind.github.io/reversemarkdown-net/)

Fast, spec-compliant HTML to Markdown converter for .NET, built on AngleSharp's HTML5 parser, with
seven output flavors and a preprocessing pipeline for real-world HTML. It is
[trimming and Native AOT ready](https://mysticmind.github.io/reversemarkdown-net/guide/supported-frameworks#trimming-and-native-aot).
Its companion package,
**[ReverseMarkdown.Readability](https://github.com/mysticmind/reversemarkdown-readability)**, extracts just the article from a web page, like Firefox Reader View;
it has moved out to its own repository.

📖 [Documentation](https://mysticmind.github.io/reversemarkdown-net/) · Using v5? See the [v5 docs](https://github.com/mysticmind/reversemarkdown-net/blob/5.x/README.md).

Find it useful? [Sponsor ReverseMarkdown ❤](https://github.com/sponsors/mysticmind)

[![GitHub Sponsor](https://img.shields.io/static/v1?label=GitHub%20Sponsor&message=%E2%9D%A4&logo=GitHub)](https://github.com/sponsors/mysticmind)

## Packages

| Package | What it does |
|---|---|
| [ReverseMarkdown](https://www.nuget.org/packages/ReverseMarkdown/) | Converts HTML to Markdown in seven flavors. |
| [ReverseMarkdown.Readability](https://www.nuget.org/packages/ReverseMarkdown.Readability/) (0.x) | Extracts the main content of a web page as Markdown, with title, author and date. Moved to its own repository: [reversemarkdown-readability](https://github.com/mysticmind/reversemarkdown-readability) · [Docs](https://mysticmind.github.io/reversemarkdown-readability/) |

## Install

```bash
dotnet add package ReverseMarkdown
dotnet add package ReverseMarkdown.Readability   # optional: main-content extraction
```

## Quick start

Convert HTML to Markdown:

```cs
var converter = new ReverseMarkdown.Converter();

string markdown = converter.Convert("<p>This is <strong>bold</strong> and <a href=\"https://example.com\">a link</a>.</p>");
// This is **bold** and [a link](https://example.com).
```

Extract just the article from a whole web page:

```cs
using ReverseMarkdown.Readability;

var article = converter.ExtractMainContent(pageHtml);

Console.WriteLine(article.Title);    // Five Caching Strategies
Console.WriteLine(article.Author);   // Priya Raman
Console.WriteLine(article.Markdown); // the article, without navigation, sidebars, ads or footers
```

## Sponsors

Built and maintained in my spare time. [Sponsoring](https://github.com/sponsors/mysticmind) keeps it fast
and up to date; Silver sponsors and above get their logo here.

### Featured sponsor

ReverseMarkdown is sponsored by [Byteful](https://byteful.com/?utm_source=github&utm_medium=github-sponsor&utm_campaign=reversemarkdown_net_github_sponsorship).

[![Sponsor advertisement: Byteful, ethically sourced proxies, built in the UK. Use code REVERSEMD10 for 10% off.](https://raw.githubusercontent.com/mysticmind/reversemarkdown-net/master/assets/sponsors/slot-1.png)](https://byteful.com/?utm_source=github&utm_medium=github-sponsor&utm_campaign=reversemarkdown_net_github_sponsorship)

*Sponsored. Claims in the banner are Byteful's own.*

**Your logo here?** [Become a sponsor](https://github.com/sponsors/mysticmind).

## ReverseMarkdown

### Flavors

Choose the output with `new Config { Flavor = Config.MarkdownFlavor.GitHub }`. See [Flavors](https://mysticmind.github.io/reversemarkdown-net/flavors/).

| Flavor | Produces |
|---|---|
| `Default` | Clean, general-purpose Markdown |
| `GitHub` | GitHub Flavored Markdown: pipe tables, task lists, `~~` strikethrough, autolinks, `$` math |
| `CommonMark` | CommonMark, round-trip faithful (100% against cmark-gfm) |
| `Slack` | Slack mrkdwn: `*bold*`, `_italic_`, `~strike~`, `•` bullets |
| `Telegram` | Telegram MarkdownV2 with its escaping rules |
| `MultiMarkdown` | MultiMarkdown: metadata, footnotes, definition lists, math |
| `Pandoc` | Pandoc Markdown: front matter, footnotes, definition lists, math, fenced divs |

### What it converts

- **Text and structure**: headings, paragraphs, emphasis, block quotes, nested and task lists,
  horizontal rules, line breaks, with Markdown-significant characters escaped correctly.
- **Tables**: pipe tables with alignment, captions and header detection; nested tables and lists in
  cells are handled by [configurable rules](https://mysticmind.github.io/reversemarkdown-net/configuration#tables).
- **Links and images**: smart `href` handling, URI-scheme allow-lists, and base64 images included,
  skipped or saved to disk.
- **Code**: inline code and fenced blocks with the language kept from `language-x` classes.
- **Footnotes, math, abbreviations and definition lists** in the flavors that support them.
- **Front matter**: YAML front matter from the page's title, author, description and keywords, in
  every flavor, or from fields you choose. See [Front matter](https://mysticmind.github.io/reversemarkdown-net/configuration#front-matter).
- **Unknown tags**: passed through, dropped, unwrapped or reported, your choice.

All options are in the [configuration reference](https://mysticmind.github.io/reversemarkdown-net/configuration).

### Preprocessing real-world HTML

`Config.Preprocess` is a chainable pipeline that shapes the HTML before it converts: remove or
unwrap elements, rename or replace them, strip styles, scripts and attributes, recover formatting
from inline CSS (Word and Outlook exports), shift heading levels with `ShiftHeadings()`, and resolve
relative URLs, including `srcset` and lazy-loading attributes, or rewrite every URL your way with
`RewriteUrls()`. Standardizing steps rewrite generator markup into clean Markdown: `StandardizeMath()`
(KaTeX, MathJax, MathML), `StandardizeCodeBlocks()` (syntax highlighters, without line numbers),
`StandardizeFootnotes()` (Substack, arXiv and other plugins), `RestructureBlockLinks()` and
`RemoveHeadingPermalinks()`.
See [HTML Preprocessing](https://mysticmind.github.io/reversemarkdown-net/preprocessing).

### Extending and output

- **Markdown DOM**: `Parse` gives a mutable Markdown DOM to reshape before `Render`.
- **Custom readers and tag aliases** for elements you want converted your way. See [Extending](https://mysticmind.github.io/reversemarkdown-net/extending).
- **Streaming**: read HTML from a `Stream` with `Convert(Stream)` or `Parse(Stream)`, which detect
  the encoding as a browser does, and write straight to a `TextWriter` or file, sync or async,
  without building the whole string. See [Getting Started](https://mysticmind.github.io/reversemarkdown-net/guide/getting-started).

### Performance and platforms

Roughly **2 to 2.6× faster** than v5 with about **2.7× less memory** ([benchmarks](https://mysticmind.github.io/reversemarkdown-net/guide/performance)).
Targets `netstandard2.0`, `net8.0`, `net9.0` and `net10.0`, so it runs on .NET Framework 4.6.1+,
.NET Core, Mono and Unity, and is [trimming and Native AOT ready](https://mysticmind.github.io/reversemarkdown-net/guide/supported-frameworks#trimming-and-native-aot).

## ReverseMarkdown.Readability

> **Moved: ReverseMarkdown.Readability has moved out of this repository to its own repository,
> [mysticmind/reversemarkdown-readability](https://github.com/mysticmind/reversemarkdown-readability).** Its code, issues, releases and
> [documentation](https://mysticmind.github.io/reversemarkdown-readability/) live there now. The NuGet package name is unchanged.

> **Early version (0.x).** The API may change before 1.0, and extraction results improve between versions.

`converter.ExtractMainContent(html)` returns the main content of a web page and its metadata, in
the spirit of Firefox Reader View ([Readability](https://github.com/mozilla/readability)) and [Defuddle](https://github.com/kepano/defuddle), written from scratch on AngleSharp and
ReverseMarkdown. It runs in .NET with no browser or JavaScript runtime.

- **Clean content**: the article without navigation, sidebars, ads, share bars, cookie banners,
  author boxes or "related posts". Math, footnotes and code blocks from common generators come out
  clean, and links always come out as Markdown, whatever the flavor.
- **Metadata**: `Title`, `Author`, `Description`, `SiteName`, `Published`, `Language`, `Image`,
  `Favicon`, `Domain` and `WordCount`, read from OpenGraph, JSON-LD and meta tags, or from the byline
  and date next to the headline. Pandoc and MultiMarkdown output includes them as front matter.
- **Steering**: `ContentSelector` names the content outright, `RemoveSelectors` and `KeepSelectors`
  adjust what is removed, and each removal pass can be switched off.
- **Diagnostics**: see which element was chosen and every element removed, with the reason.
- **Quality**: tested against all 250 pages of Defuddle's test corpus, at a mean content F1 of 96%.

See the [ReverseMarkdown.Readability documentation](https://mysticmind.github.io/reversemarkdown-readability/) to get started.

## Documentation

The full guide lives at **[mysticmind.github.io/reversemarkdown-net](https://mysticmind.github.io/reversemarkdown-net/)**:

- [Getting Started](https://mysticmind.github.io/reversemarkdown-net/guide/getting-started)
- [Performance](https://mysticmind.github.io/reversemarkdown-net/guide/performance)
- [Flavors](https://mysticmind.github.io/reversemarkdown-net/flavors/)
- [Configuration reference](https://mysticmind.github.io/reversemarkdown-net/configuration)
- [HTML Preprocessing](https://mysticmind.github.io/reversemarkdown-net/preprocessing)
- [Extending (custom readers, recipes)](https://mysticmind.github.io/reversemarkdown-net/extending)
- [ReverseMarkdown.Readability: extract main content](https://mysticmind.github.io/reversemarkdown-readability/) (separate site)
- [Migrating from v5](https://mysticmind.github.io/reversemarkdown-net/migration)

## Acknowledgements

- A very early version of ReverseMarkdown drew on ideas from the Ruby converter [xijo/reverse_markdown](https://github.com/xijo/reverse_markdown), which also gave it its name.
- HTML parsing is done by [AngleSharp](https://anglesharp.github.io/).
- Conversion is tested against the [CommonMark spec](https://spec.commonmark.org/), [cmark-gfm](https://github.com/github/cmark-gfm) and [pandoc](https://pandoc.org/).

## License

[MIT License](https://github.com/mysticmind/reversemarkdown-net/blob/master/LICENSE). Copyright © 2015-2026 Babu Annamalai.
