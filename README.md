# ![](https://raw.githubusercontent.com/mysticmind/reversemarkdown-net/master/assets/logo-48.png) ReverseMarkdown

[![Build status](https://github.com/mysticmind/reversemarkdown-net/actions/workflows/ci.yaml/badge.svg)](https://github.com/mysticmind/reversemarkdown-net/actions/workflows/ci.yaml) [![NuGet Version](https://badgen.net/nuget/v/reversemarkdown)](https://www.nuget.org/packages/ReverseMarkdown/) [![Docs](https://img.shields.io/badge/docs-vitepress-brightgreen)](https://mysticmind.github.io/reversemarkdown-net/)

Fast, spec-compliant HTML to Markdown converter for .NET, built on AngleSharp's HTML5 parser.

📖 [Documentation](https://mysticmind.github.io/reversemarkdown-net/) · Using v5? See the [v5 docs](https://github.com/mysticmind/reversemarkdown-net/blob/5.x/README.md).

Find it useful? [Sponsor ReverseMarkdown ❤](https://github.com/sponsors/mysticmind)

[![GitHub Sponsor](https://img.shields.io/static/v1?label=GitHub%20Sponsor&message=%E2%9D%A4&logo=GitHub)](https://github.com/sponsors/mysticmind)

## Install

```bash
dotnet add package ReverseMarkdown
```

## Quick start

```cs
var converter = new ReverseMarkdown.Converter();

string markdown = converter.Convert("<p>This is <strong>bold</strong> and <a href=\"https://example.com\">a link</a>.</p>");
// This is **bold** and [a link](https://example.com).
```

Choose an output flavor (GitHub, CommonMark, Slack, Pandoc and more) with
`new Converter(new Config { Flavor = Config.MarkdownFlavor.GitHub })`. See
[Getting Started](https://mysticmind.github.io/reversemarkdown-net/guide/getting-started) for configuration,
`TextWriter` output and [HTML preprocessing](https://mysticmind.github.io/reversemarkdown-net/preprocessing).

## Features

- **Seven flavors**: Default, GitHub, CommonMark, Slack, Telegram, MultiMarkdown and Pandoc.
- **Spec-compliant and fast**: 100% CommonMark/GFM round-trips, 2–2.6× faster than v5, Native AOT ready.
- **Extensible**: [HTML preprocessing](https://mysticmind.github.io/reversemarkdown-net/preprocessing), custom readers and a Markdown DOM.
- **Main-content extraction** (preview): [ReverseMarkdown.Readability](https://mysticmind.github.io/reversemarkdown-net/readability) gets just the article from a web page, with title, author and date, like Firefox Reader View.

## Sponsors

Built and maintained in my spare time. [Sponsoring](https://github.com/sponsors/mysticmind) keeps it fast
and up to date; Silver sponsors and above get their logo here and on NuGet.

### Founding sponsor

ReverseMarkdown is sponsored by [Byteful](https://byteful.com/?utm_source=github&utm_medium=github-sponsor&utm_campaign=reversemarkdown_net_github_sponsorship).

[![Sponsor advertisement: Byteful, ethically sourced proxies, built in the UK. Use code REVERSEMD10 for 10% off.](https://raw.githubusercontent.com/mysticmind/reversemarkdown-net/master/assets/sponsors/byteful-728.png)](https://byteful.com/?utm_source=github&utm_medium=github-sponsor&utm_campaign=reversemarkdown_net_github_sponsorship)

*Sponsored. Claims in the banner are Byteful's own.*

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

Inspired by the Ruby converter [xijo/reverse_markdown](https://github.com/xijo/reverse_markdown).

## License

[MIT License](https://github.com/mysticmind/reversemarkdown-net/blob/master/LICENSE). Copyright © Babu Annamalai.
