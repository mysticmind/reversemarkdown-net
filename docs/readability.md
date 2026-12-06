# Extract main content

**ReverseMarkdown.Readability** gets the main content of a web page: the article, without
navigation, ads, sidebars, cookie banners and other page furniture, as clean Markdown, together with
the page's title, author, publication date and other metadata. It works like Firefox Reader View
(Readability) and Defuddle, written from scratch on AngleSharp and ReverseMarkdown.

::: warning Early version
ReverseMarkdown.Readability is an early version (0.x). The API may change before 1.0, and extraction
results improve between versions.
:::

## Install

It is a separate package that builds on ReverseMarkdown:

```bash
dotnet add package ReverseMarkdown.Readability
```

## Quick start

`ExtractMainContent` is an extension method on `Converter`, so the converter's flavor and options
decide how the Markdown is written. Given the HTML of a blog post with a navigation bar, a share bar,
a sidebar and a footer:

snippet: sample_readability_extract

Only the article remains. The page title is returned separately (see below), so the heading that
repeats it is dropped from the content.

Links and emphasis always come out as Markdown, even in the GitHub and CommonMark flavors, whose
default for ordinary conversion is to keep inline tags as HTML.

## Fetching a page

`ExtractMainContent` takes the page's HTML rather than a URL. Getting the HTML is a separate job
with many valid answers (a plain HTTP request, a headless browser for pages that render with
JavaScript, a crawler, a proxy service, a cache or an archive), so it stays yours to choose. It also
keeps extraction free of network calls: synchronous, deterministic and safe to run on untrusted
input.

With `HttpClient`, pass the page's URL as `BaseUrl` so its relative links and images resolve:

snippet: sample_readability_fetch

To go through a proxy, or to identify your client, configure the `HttpClient`:

snippet: sample_readability_fetch_proxy

A few things worth knowing when fetching:

- **JavaScript-rendered pages** return little more than an empty shell to a plain request. Render
  them in a headless browser (such as Playwright for .NET) and pass its page content instead.
- **Identify your client** with a `User-Agent`, and respect each site's `robots.txt` and terms.
- **Reuse one `HttpClient`** across requests rather than creating one per page.

## Metadata

The page's metadata comes back alongside the content. Each field is read from the most specific
source available: OpenGraph and article tags, JSON-LD (schema.org), standard meta tags, and finally
the page itself (a byline or date written next to the headline, the nearest `<time>`).

snippet: sample_readability_metadata

| Property | What it holds |
|---|---|
| `Markdown`, `Html`, `Text` | The main content as Markdown, as cleaned HTML, and as plain text |
| `Document` | The parsed Markdown DOM, to reshape or chunk before rendering |
| `Title` | The headline, without a trailing site name ("- Wikipedia", "\| Site") |
| `Author`, `Description`, `SiteName` | Byline, summary and publisher |
| `Published`, `PublishedDate` | The date as written, and parsed |
| `Language`, `Image`, `Favicon`, `Url`, `Domain` | Page language, lead image, icon, canonical URL and host |
| `WordCount` | Words in the main content |
| `SchemaOrg`, `MetaTags` | The raw JSON-LD blocks and meta tags, for anything else you need |
| `Source`, `Diagnostics` | How the content was chosen, and why (see [Diagnostics](#diagnostics)) |

Flavors that write front matter (Pandoc and MultiMarkdown) include the title, author, date and
description in it:

snippet: sample_readability_frontmatter

## Steering the extraction

The heuristics fit most article pages. When a page comes out wrong, three options take over.

`ContentSelector` names the content element outright, skipping scoring:

snippet: sample_readability_contentselector

`RemoveSelectors` removes more, and `KeepSelectors` protects elements from every removal pass:

snippet: sample_readability_removekeep

Each removal pass can also be switched off on its own: `RemoveHiddenElements`,
`RemoveExactSelectors`, `RemovePartialSelectors` and `RemoveLowScoring`, as well as
`RemoveTitleHeading` and `RemoveImages`.

## Diagnostics

Turn on `Diagnostics` to see which element was chosen as the content and every element removed,
with the pass that removed it and why. Attach this to a bug report and the cause is usually obvious.

snippet: sample_readability_diagnostics

`Diagnostics.Attempts` also lists the runs made: when too little text survives, extraction runs
again with gentler settings and keeps the result only if it recovers substantially more.

## How it works

1. **Standardize.** Math, footnotes and code blocks from common generators are rewritten into
   shapes the converter reads, using the core
   [standardizing steps](/preprocessing#standardizing-generator-markup): `StandardizeMath`,
   `StandardizeFootnotes` and `StandardizeCodeBlocks`.
2. **Choose the container.** Well-known content containers (`article`, `main`, `.entry-content`,
   classes named for an article body) are scored on their prose; without one, paragraphs vote for
   their parents. Listing pages and page-builder layouts that split an article across sections are
   recognized.
3. **Clean inside it.** Separate passes remove hidden elements, navigation and other clutter by
   role and class, blocks that score as boilerplate (link lists, "subscribe" boxes), and author
   blocks and datelines before the article.
4. **Normalize.** Lazy-loaded images get their real source, relative URLs become absolute, card
   links and heading permalinks are tidied, and whitespace is collapsed as a browser renders it.
5. **Convert** with the converter's flavor and options. Its own `Config.Preprocess` steps run on the
   extracted content.

## Coming from Readability or Defuddle

The result's fields line up with both:

| ReverseMarkdown.Readability | Readability (Firefox Reader View) | Defuddle |
|---|---|---|
| `Markdown` | | `contentMarkdown` |
| `Html` | `content` | `content` |
| `Text` | `textContent` | |
| `Title` | `title` | `title` |
| `Author` | `byline` | `author` |
| `Description` | `excerpt` | `description` |
| `SiteName` | `siteName` | `site` |
| `Published` | `publishedTime` | `published` |
| `Language` | `lang` | `language` |
| `Image`, `Favicon`, `Domain` | | `image`, `favicon`, `domain` |
| `WordCount` | `length` (characters) | `wordCount` |
| `SchemaOrg`, `MetaTags` | | `schemaOrgData`, `metaTags` |
| `Diagnostics` | | `debug` |
| `Document` (Markdown DOM) | | |

It runs in .NET with no JavaScript runtime or browser, works on HTML you already have, and is
trimming and Native AOT ready.

## Quality

Extraction is tested against all 250 pages of Defuddle's own test corpus, comparing the words of
the extracted content and the metadata with Defuddle's expected output. Each page's score is kept
as a baseline, and any change that lowers one fails the build. The current mean content F1 is 96%.

## Limitations

- It works on HTML you pass in; it does not fetch pages.
- Site-specific layouts (social media posts, issue trackers, comment threads) are extracted with the
  general rules, which fit them less well than articles.
- The boilerplate phrases it recognizes ("subscribe to our", "all rights reserved") are English.
