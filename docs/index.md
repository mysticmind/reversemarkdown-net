---
layout: home

hero:
  name: ReverseMarkdown
  text: HTML → Markdown for .NET
  tagline: A fast, spec-compliant HTML to Markdown converter. v6 is built on AngleSharp's HTML5 parser and a Markdown DOM pipeline, with seven output flavors.
  image:
    src: /logo.png
    alt: ReverseMarkdown
  actions:
    - theme: brand
      text: Get Started
      link: /guide/getting-started
    - theme: alt
      text: Flavors
      link: /flavors/
    - theme: alt
      text: View on GitHub
      link: https://github.com/mysticmind/reversemarkdown-net

features:
  - title: Seven flavors
    details: Default, GitHub, CommonMark, Slack, Telegram, MultiMarkdown, and Pandoc - selected with a single Flavor enum.
  - title: Spec-compliant round-trips
    details: CommonMark and GitHub Flavored Markdown round-trip at 100% against canonical cmark-gfm; MultiMarkdown and Pandoc verified against canonical pandoc.
  - title: HTML preprocessing
    details: Shape the source markup before it converts - remove or unwrap elements, rename and replace them, strip styles and scripts, resolve relative URLs.
    link: /preprocessing
    linkText: See the pipeline
  - title: Extensible
    details: Plug in custom readers, alias tags, or transform the Markdown DOM directly via Parse/Render.
  - title: Write to a TextWriter
    details: Convert and Render can write straight to a file or any other TextWriter, skipping the full-size output string on large documents.
    link: /guide/getting-started#writing-to-a-textwriter
    linkText: How to use it
  - title: Main-content extraction
    details: The ReverseMarkdown.Readability package gets just the article from a web page, with title, author and date, like Firefox Reader View. It now lives in its own repository.
    link: https://mysticmind.github.io/reversemarkdown-readability/
    linkText: Extract main content
  - title: Fast and lean
    details: Roughly 2 to 2.6× faster than v5 with about 2.7× less memory. 6.3.0 cuts allocations by up to 58% on real-world pages.
    link: /guide/performance
    linkText: See the benchmarks
  - title: Broad framework support
    details: Targets netstandard2.0, net8.0, net9.0, and net10.0 - runs on .NET Framework 4.6.1+, .NET Core 2.0+, Mono, and Unity.
  - title: Trimming & Native AOT ready
    details: The default conversion path uses no reflection, so it publishes clean under trimming and Native AOT. Add custom readers with RegisterReader. CI fails on any trim/AOT warning.
    link: /guide/supported-frameworks#trimming-and-native-aot
    linkText: How it works
---

<div class="vp-doc" style="max-width: 1152px; margin: 48px auto 0; padding: 0 24px; text-align: center;">

## Sponsors

ReverseMarkdown is built and maintained in my spare time. If your company relies on it,
[sponsoring on GitHub](https://github.com/sponsors/mysticmind) keeps it fast, correct, and up to date.
Gold and Platinum sponsors are featured right here.

[Become a sponsor](https://github.com/sponsors/mysticmind)

</div>
