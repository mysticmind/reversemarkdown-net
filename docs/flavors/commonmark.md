# CommonMark

The CommonMark flavor produces round-trip-faithful [CommonMark](https://commonmark.org/): soft
line breaks are preserved, markup-significant characters are escaped, and line-start markers are
escaped so literal text is not reinterpreted.

snippet: sample_commonmark

The legacy `CommonMark = true` switch is an obsolete alias of `Flavor = MarkdownFlavor.CommonMark`.

## Options

These options apply to the CommonMark flavor (the first two to GitHub as well):

- **`CommonMarkUseHtmlInlineTags`** *(default `true`)* - emit HTML for inline tags
  (`em`/`strong`/`a`) to avoid delimiter edge cases. With `false`, they are written as Markdown;
  tags CommonMark has no Markdown for, such as `del`, `sup` and `kbd`, stay HTML.
- **`CommonMarkPassThroughHtmlBlocks`** *(default `true` for CommonMark)* - keep HTML blocks as
  raw HTML, as the spec's round-trip needs: `Convert` returns input that starts with a block tag
  (`<div>`, `<h1>`, `<table>` and others) or holds a comment unchanged, and every `<div>` is
  written as raw HTML. Set it to `false` to convert a whole page.
- **`CommonMarkIntrawordEmphasisSpacing`** *(default `false`)* - insert spaces to avoid intraword
  emphasis, so `he<strong>ll</strong>o` becomes `he **ll** o`.

snippet: sample_commonmark_options

## Fidelity

The CommonMark flavor round-trips all 651 examples in the CommonMark spec (HTML → Markdown → HTML)
against canonical cmark-gfm, with the default options.
