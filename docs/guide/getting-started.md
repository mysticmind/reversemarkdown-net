# Getting Started

## Install

::: code-group

```bash [.NET CLI]
dotnet add package ReverseMarkdown
```

```powershell [Package Manager]
Install-Package ReverseMarkdown
```

:::

## Basic usage

The examples below assume `using ReverseMarkdown;`.

snippet: sample_basic_usage

Result:

```txt
This a sample **paragraph** from [my site](http://test.com)
```

## With configuration

Options are organized into groups on `Config`. Select an output flavor with `Flavor`, and set
grouped options such as `Links`, `Formatting`, and `Tags`:

snippet: sample_with_config

## Reading from a stream

`Convert` also takes a `Stream`, such as a file or an HTTP response body. The bytes are decoded the
way a browser decodes them: from a byte order mark, then a `<meta charset>` or `http-equiv`
declaration, falling back to UTF-8. That gets pages in other encodings right where reading them into
a string yourself would guess wrong.

snippet: sample_read_from_stream

`ConvertAsync` reads the stream without blocking:

snippet: sample_read_from_http

The result is the same as converting the decoded string, preprocessing steps included. `Parse` has
the same overloads. The stream is read to the end and left open. Decoding takes one extra parse, so
a stream costs about 15% more than a string you already have.

Pages in legacy encodings such as windows-1252 or Shift_JIS need the code page encodings registered
once on .NET (not .NET Framework): `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`.

## Writing to a TextWriter

`Convert` returns the Markdown as a string. When the output is headed for a file or any other
`TextWriter`, pass the writer instead and the Markdown is written to it directly:

snippet: sample_stream_to_writer

The output is identical to the string overload, including trimming and the configured
`Formatting.OutputLineEnding`. The gain is peak memory, not speed: the converter still renders into
an internal buffer, but it skips the full-size copies the string overload makes to produce the final
string, which matters on large documents.

The input, string or [stream](#reading-from-a-stream), is parsed into an in-memory document before
anything is written.

The converter writes to the writer but does not flush, close or dispose it; that stays with the
caller (the `using` above does it for a file).

`Render` has the same overload for a document you have already parsed (see
[Transform the Markdown DOM](/extending#transform-the-markdown-dom)):

snippet: sample_render_to_writer

One exception: with the Slack, CommonMark and GitHub flavors, `Convert(html, writer)` and
`ConvertAsync` still build the string internally before writing it out. The output is correct, but
there is no memory saving.

### Writing asynchronously

The overloads above write synchronously. ASP.NET Core disallows synchronous writes to the response
body by default, so a writer over `Response.Body` throws an `InvalidOperationException` once its
buffer fills. Use `ConvertAsync` there, which awaits every write and takes a `CancellationToken`:

snippet: sample_convert_async

Parsing and rendering still run synchronously before the first write; only the output is
asynchronous. The output is identical to the other overloads, and `RenderAsync` covers a document
you have already parsed.

## Converting a web page

The converter takes HTML you already have. Fetching it is up to you: a plain HTTP request, a
headless browser for pages that render with JavaScript, a crawler, a proxy service or a cache. With
`HttpClient`, a few preprocessing steps make a fetched page convert well:

snippet: sample_convert_webpage

`ResolveRelativeUrls` takes the page's URL, so links and images keep working once the Markdown is out
of the page. The [standardizing steps](/preprocessing#standardizing-generator-markup) turn math,
syntax-highlighted code and footnote plugins into clean Markdown; add them before `RemoveScripts`,
since MathJax keeps its source in scripts.

To go through a proxy, or to identify your client, configure the `HttpClient`:

snippet: sample_http_client_proxy

A few things worth knowing when fetching:

- **JavaScript-rendered pages** return little more than an empty shell to a plain request. Render
  them in a headless browser (such as Playwright for .NET) and convert its page content instead.
- **Identify your client** with a `User-Agent`, and respect each site's `robots.txt` and terms.
- **Reuse one `HttpClient`** across requests rather than creating one per page.

This converts the whole page, navigation and footer included. To get just the article, with its
title, author and date, see
[ReverseMarkdown.Readability](https://mysticmind.github.io/reversemarkdown-readability/guide/getting-started).

See [Configuration](/configuration) for the full option reference and [Flavors](/flavors/) for the
available output flavors.
