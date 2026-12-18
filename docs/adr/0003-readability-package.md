# ADR 0003 - Main-content extraction as ReverseMarkdown.Readability

- Status: **Accepted**
- Date: 2026-12-06
- Context branch: `feat/readability`
- Update 2026-12-18: the package moved to its own repository,
  [mysticmind/reversemarkdown-readability](https://github.com/mysticmind/reversemarkdown-readability), released and documented separately. The
  decision to make it a separate package stands; the notes below on releasing both packages
  together describe the period it lived here.

## Context

A large share of HTML-to-Markdown conversion today is of whole web pages: scraping for RAG and
AI agents, clipping articles, archiving. Converting a whole page yields its navigation, sidebars,
cookie banners and footers along with the article. Reader-mode extraction (Firefox Reader View's
Readability.js, Defuddle in Obsidian Web Clipper) solves this in JavaScript; .NET had SmartReader
(a Readability port) and no extractor built around a Markdown pipeline.

ReverseMarkdown already had the pieces: AngleSharp parsing, a `Config.Preprocess` pipeline over the
DOM, a Markdown DOM, and flavor writers. The open questions were where extraction should live, what
it should be built on, and how to know it is good.

## Decision

1. **A separate package, `ReverseMarkdown.Readability`.** Extraction is an extension method,
   `converter.ExtractMainContent(html, ExtractOptions?)`, returning `MainContent`: Markdown, HTML,
   text, the Markdown DOM, metadata and optional diagnostics. Field names follow Readability.js and
   Defuddle where they overlap.
2. **Written from scratch on AngleSharp and ReverseMarkdown.** No SmartReader dependency. Defuddle
   (MIT) is the design reference; its selector and pattern lists are not copied. Our lists are
   small, generic and curated, with no per-site entries.
3. **Container first, then clean.** Score well-known and name-matched content containers on prose;
   fall back to paragraph scoring, widened across sibling sections (page builders); detect listing
   pages. Then clean inside the container with separate, switchable passes (hidden, exact selectors,
   class and id keywords, low-score blocks, bylines and datelines), and re-run with gentler settings
   when too little text survives, keeping a retry only if it at least doubles the words.
4. **Generator markup is standardized in core, opt-in.** Math (KaTeX, MathJax, MathML), syntax
   highlighters, footnote plugins, block-wrapping links and heading permalinks are rewritten by
   core `Config.Preprocess` steps (`StandardizeMath`, `StandardizeCodeBlocks`,
   `StandardizeFootnotes`, `RestructureBlockLinks`, `RemoveHeadingPermalinks`). Readability calls
   them; core users get them without extraction.
5. **Clean Markdown regardless of flavor.** Extraction parses with `ParseOptions.MarkdownInline`, a
   per-call core option, so links and emphasis are Markdown even in the CommonMark-based flavors
   whose default keeps inline tags as HTML. The caller's `Config` is never modified.
6. **Measured against Defuddle's corpus, with a ratchet.** All 250 Defuddle fixtures (MIT,
   licence kept with them) are tests. Each page's content F1 (word overlap with Defuddle's expected
   output) and metadata matches are stored in `baseline.json`; any drop fails the build, and
   improvements raise the baseline. Where Defuddle is inconsistent, correctness wins over parity
   (for example, a title suffix naming the site's own domain is always trimmed).
7. **Version 0.1.0, not a prerelease.** nuget.org hides prerelease packages from search and they
   need `--prerelease` to install; 0.x still signals that the API may change before 1.0.

## Consequences

### Positive
- Its own NuGet listing, named for what people search for ("readability"), and its own release
  pace for heuristics that will keep improving, without behavior changes in core.
- The core library stays a converter: extraction is opt-in and changes no existing output.
- Quality is a number, not an impression: 96% mean content F1 across the corpus at release, and no
  change lands that lowers a page's score unnoticed.
- The standardizing steps improved core conversion for documentation, blog and arXiv HTML.
- Trimming and Native AOT safe: JSON-LD is read with `JsonDocument`, and the AOT smoke app runs an
  extraction.

### Negative / costs
- Two packages to release together: Readability depends on the core API it was built with (6.4.0).
- Heuristics are inherently imperfect; some pages will be wrong. `ContentSelector`,
  `RemoveSelectors`, `KeepSelectors` and the diagnostics removal log are the mitigation.
- Boilerplate phrases are English only.
- The corpus is 3.6 MB of test data, including snapshots of real pages kept as Defuddle keeps them.

### Notes
- Site-specific layouts (social posts, issue trackers, comment threads) are left to the general
  rules. Dedicated extractors belong in a later `ReverseMarkdown.Web` package, alongside fetching,
  crawling with proxy support, a CLI and an MCP server.
- Building on the core standardizing steps surfaced core bugs that were fixed rather than worked
  around: math detection matched any class containing "math", and GitHub math was written as
  `\(...\)`, which GitHub does not render.

## Alternatives considered

- **Extraction inside the core package.** Reaches every existing user on upgrade, but ties volatile
  heuristics to the core's stability promises and release pace, and gives extraction no listing of
  its own. Rejected; the core README and NuGet description point to the package instead.
- **SmartReader for extraction.** Fastest route, but a third-party dependency in the critical path,
  an HTML-centric design, and no control over quality. Rejected.
- **Porting Defuddle line by line.** Its ~700 selector and pattern lists are years of per-site
  patches and English-only regexes; copying them would also carry an MIT notice. Rejected in favour
  of its architecture with our own curated lists.
- **Exact-match golden files against Defuddle's output.** Defuddle writes Markdown with Turndown, so
  formatting differs by design. Rejected in favour of word-overlap scoring plus our own exact golden
  fixtures for formatting.
- **0.1.0-preview.** Honest, but invisible in default NuGet search. Rejected for 0.1.0.

## Validation

- Readability tests: unit tests per behavior, exact golden fixtures, asserted documentation samples,
  and the 250-page Defuddle ratchet, on net8.0, net9.0 and net10.0.
- Core tests cover the standardizing steps, `ParseOptions.MarkdownInline` and the math fixes, with
  each step's documentation sample asserted.
- CI runs both suites, and the Native AOT smoke app publishes with no trim or AOT warnings and
  performs an extraction.
