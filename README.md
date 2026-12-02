# Meet ReverseMarkdown

![ReverseMarkdown logo](https://raw.githubusercontent.com/mysticmind/reversemarkdown-net/master/assets/logo.png)

[![Build status](https://github.com/mysticmind/reversemarkdown-net/actions/workflows/ci.yaml/badge.svg)](https://github.com/mysticmind/reversemarkdown-net/actions/workflows/ci.yaml) [![NuGet Version](https://badgen.net/nuget/v/reversemarkdown)](https://www.nuget.org/packages/ReverseMarkdown/) [![Docs](https://img.shields.io/badge/docs-vitepress-brightgreen)](https://mysticmind.github.io/reversemarkdown-net/)

ReverseMarkdown is a HTML to Markdown converter library in C#. v6 uses AngleSharp's HTML5-compliant parser and a Markdown DOM pipeline for reliable, performant conversion.

> **📖 Full documentation: [mysticmind.github.io/reversemarkdown-net](https://mysticmind.github.io/reversemarkdown-net/)**

> **Using v5.x?** See the [v5.x documentation](https://github.com/mysticmind/reversemarkdown-net/blob/5.x/README.md).

If you have used and benefitted from this library, please feel free to sponsor me!

[![GitHub Sponsor](https://img.shields.io/static/v1?label=GitHub%20Sponsor&message=%E2%9D%A4&logo=GitHub)](https://github.com/sponsors/mysticmind)

## Install

```bash
dotnet add package ReverseMarkdown
```

## Quick start

```cs
var converter = new ReverseMarkdown.Converter();

string html = "This a sample <strong>paragraph</strong> from <a href=\"http://test.com\">my site</a>";

string result = converter.Convert(html);
// This a sample **paragraph** from [my site](http://test.com)
```

With configuration and a flavor:

```cs
var config = new ReverseMarkdown.Config
{
    Flavor = Config.MarkdownFlavor.GitHub,
    Formatting = { RemoveComments = true },
    Links = { SmartHref = true },
};

var converter = new ReverseMarkdown.Converter(config);
```

See [Getting Started](https://mysticmind.github.io/reversemarkdown-net/guide/getting-started) for writing to a
`TextWriter`, and [HTML Preprocessing](https://mysticmind.github.io/reversemarkdown-net/preprocessing) for
cleaning up real-world HTML before it converts.

## Features

- **Seven output flavors**: Default, GitHub, CommonMark, Slack, Telegram, MultiMarkdown and Pandoc.
- **Spec-compliant**: CommonMark and GFM round-trip at 100% against cmark-gfm; MultiMarkdown and Pandoc verified against pandoc.
- **[HTML preprocessing](https://mysticmind.github.io/reversemarkdown-net/preprocessing)**: a chainable pipeline of 23 helpers to clean up markup before it converts.
- **Extensible**: custom readers, tag aliases, and a `Parse`/`Render` Markdown DOM.
- **[Streaming output](https://mysticmind.github.io/reversemarkdown-net/guide/getting-started#writing-to-a-textwriter)**: write straight to a `TextWriter`, sync or async.
- **Broad support**: `netstandard2.0` to `net10.0`; [trimming and Native AOT ready](https://mysticmind.github.io/reversemarkdown-net/guide/supported-frameworks#trimming-and-native-aot).

## Performance

v6 is roughly **2–2.6× faster** than v5 and allocates about **2.7× less memory**
(BenchmarkDotNet, .NET 9.0, Apple M1; lower is better):

| Fixture         | Mean time v5 → v6                  | Allocated v5 → v6            |
| --------------- | ---------------------------------- | --------------------------- |
| 1000 paragraphs | 13.7 → **5.2 ms** (2.6× faster)    | 21 → **7 MB** (2.8× less)   |
| 10k paragraphs  | 119.1 → **63.1 ms** (1.9× faster)  | 183 → **67 MB** (2.7× less) |
| huge.html       | 540.6 → **244.3 ms** (2.2× faster) | 779 → **288 MB** (2.7× less)|

See the [Performance guide](https://mysticmind.github.io/reversemarkdown-net/guide/performance) for the
chart, details, and how to reproduce the benchmark.

## Sponsors

ReverseMarkdown is built and maintained in my spare time. If your company relies on it,
[sponsoring](https://github.com/sponsors/mysticmind) keeps it fast, correct, and up to date.
Silver sponsors and above can choose to have their logo here and on the
[NuGet package page](https://www.nuget.org/packages/ReverseMarkdown/); Gold and Platinum sponsors are
also featured on the [docs site](https://mysticmind.github.io/reversemarkdown-net/).

### Founding sponsor

ReverseMarkdown is sponsored by [Byteful](https://byteful.com/?utm_source=github&utm_medium=github-sponsor&utm_campaign=reversemarkdown_net_github_sponsorship).
The banner below is their advertisement.

<a href="https://byteful.com/?utm_source=github&utm_medium=github-sponsor&utm_campaign=reversemarkdown_net_github_sponsorship">
  <img src="https://raw.githubusercontent.com/mysticmind/reversemarkdown-net/master/assets/sponsors/byteful.png" alt="Sponsor advertisement: Byteful, ethically sourced proxies, built in the UK. Use code REVERSEMD10 for 10% off." width="600">
</a>

<sub>Sponsored. Claims in the banner are Byteful's own.</sub>

**Your logo here?** [Become a sponsor](https://github.com/sponsors/mysticmind).

## Documentation

The full guide lives at **[mysticmind.github.io/reversemarkdown-net](https://mysticmind.github.io/reversemarkdown-net/)**:

- [Getting Started](https://mysticmind.github.io/reversemarkdown-net/guide/getting-started)
- [Performance](https://mysticmind.github.io/reversemarkdown-net/guide/performance)
- [Flavors](https://mysticmind.github.io/reversemarkdown-net/flavors/)
- [Configuration reference](https://mysticmind.github.io/reversemarkdown-net/configuration)
- [HTML Preprocessing](https://mysticmind.github.io/reversemarkdown-net/preprocessing)
- [Extending (custom readers, recipes)](https://mysticmind.github.io/reversemarkdown-net/extending)
- [Migrating from v5](https://mysticmind.github.io/reversemarkdown-net/migration)

## Acknowledgements

This library's initial implementation ideas from the Ruby based Html to Markdown converter [xijo/reverse_markdown](https://github.com/xijo/reverse_markdown).

## Copyright

Copyright © Babu Annamalai

## License

ReverseMarkdown is licensed under the [MIT License](https://github.com/mysticmind/reversemarkdown-net/blob/master/LICENSE).
