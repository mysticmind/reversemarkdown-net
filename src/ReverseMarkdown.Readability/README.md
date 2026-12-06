# ReverseMarkdown.Readability

Reader-mode main-content extraction for .NET. Give it the HTML of a web page and get back the
article as clean Markdown, without navigation, ads, sidebars, cookie banners and other page
furniture, along with the page's title, author, publication date and other metadata.

It works like Firefox Reader View (Readability) and Defuddle, written from scratch on
[AngleSharp](https://anglesharp.github.io/) and
[ReverseMarkdown](https://www.nuget.org/packages/ReverseMarkdown/).

> **Preview.** The API may change before 1.0, and extraction results improve between versions.

Full documentation: [Extract main content](https://mysticmind.github.io/reversemarkdown-net/readability).

## Install

```bash
dotnet add package ReverseMarkdown.Readability --prerelease
```

## Usage

```cs
using ReverseMarkdown;
using ReverseMarkdown.Readability;

var converter = new Converter(new Config { Flavor = Config.MarkdownFlavor.GitHub });

MainContent article = converter.ExtractMainContent(html, new ExtractOptions
{
    BaseUrl = new Uri("https://example.com/blog/my-post"), // resolves relative links and images
});

Console.WriteLine(article.Title);
Console.WriteLine(article.Author);
Console.WriteLine(article.Published);
Console.WriteLine(article.Markdown);
```

## What you get

| Property | Readability (Firefox) | Defuddle |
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
| `WordCount` | | `wordCount` |
| `SchemaOrg`, `MetaTags` | | `schemaOrgData`, `metaTags` |
| `Diagnostics` | | `debug` |
| `Document` (Markdown DOM) | | |

## When a page comes out wrong

Turn on diagnostics to see which element was chosen and everything that was removed:

```cs
var article = converter.ExtractMainContent(html, new ExtractOptions { Diagnostics = true });
Console.WriteLine(article.Diagnostics!.ContentElement);
foreach (var removal in article.Diagnostics.Removals)
    Console.WriteLine(removal);
```

Then steer it with `ContentSelector` (use this element), `RemoveSelectors` (also remove these)
or `KeepSelectors` (never remove these).

## License

MIT
