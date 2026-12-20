# Configuration

Options are organized into groups on `Config`. The former flat properties still work but are
**obsolete** and forward to the grouped members shown below.

## Flavor

- **`Flavor`** - the Markdown flavor to produce (`MarkdownFlavor` enum): `Default`, `GitHub`,
  `CommonMark`, `Slack`, `Telegram`, `MultiMarkdown`, `Pandoc`. The single, canonical flavor
  selector. See [Flavors](/flavors/).
- **`GithubFlavored`** - GitHub-style conversion (br, pre → fenced code, task lists) on the
  default writer. Tables are always GFM regardless. Distinct from `Flavor = MarkdownFlavor.GitHub`
  (see [GitHub](/flavors/github)). Default `false`.
- **`CommonMarkUseHtmlInlineTags`** - in the CommonMark and GitHub flavors, emit HTML for inline
  tags to avoid delimiter edge cases. Set it to `false` for readable Markdown (`**bold**`,
  `[text](url)`); tags the flavor has no Markdown for, such as `sup` and `kbd`, stay HTML. Default
  `true`.
- **`CommonMarkPassThroughHtmlBlocks`** - in the CommonMark and GitHub flavors, keep HTML blocks as
  raw HTML: `Convert` returns input that starts with a block tag or holds a comment unchanged, and
  every `<div>` is written as raw HTML. Default `null`, which means `true` for CommonMark (an exact
  round-trip of the spec) and `false` for GitHub (everything is converted).
- **`CommonMarkIntrawordEmphasisSpacing`** - when the CommonMark flavor is selected, insert spaces
  to avoid intraword emphasis. Default `false`.

## Front matter

- **`FrontMatter`** - write YAML front matter at the top of the Markdown, in every flavor, from the
  page's `<title>` and its `author`, `description` and `keywords` meta tags. Default `false`.

snippet: sample_front_matter

Strings are always quoted, so titles with colons or quotes stay valid YAML. A page without those
fields gets no front matter. In MultiMarkdown and Pandoc, front matter replaces the flavor's own
metadata block. In the CommonMark flavor, input that `Convert` passes through unchanged (see
`CommonMarkPassThroughHtmlBlocks`) gets no front matter either.

To choose the fields yourself, fill `Meta.FrontMatter` between `Parse` and `Render`. Entries are
written in order: strings quoted, numbers and booleans plain, `DateTime` and `DateTimeOffset` as
ISO 8601, any other sequence as a list, and `null` values skipped. It works with `FrontMatter` off,
or on, to change what the page filled in.

snippet: sample_front_matter_fields

## `Formatting`

Output formatting.

- **`Formatting.CleanupSpaces`** - clean up unnecessary spaces in the output. Default `true`.
- **`Formatting.SuppressDivNewlines`** - remove prefixed newlines from `div` tags. Default `false`.
- **`Formatting.RemoveComments`** - remove comment tags with text. Default `false`.
- **`Formatting.PreAsHtml`** - treat `<pre>` (and `<pre><code>`) content as normal HTML instead of
  a code block. Default `false`.
- **`Formatting.EscapeLineStarts`** - escape markdown line starts (headings, lists, block markers)
  in plain-text output. Default `false`.
- **`Formatting.OutputLineEnding`** - output line endings, applied to both the string and the
  [`TextWriter`](/guide/getting-started#writing-to-a-textwriter) output. Default `Environment.NewLine`.
- **`Formatting.ListBulletChar`** - the unordered-list bullet character. Default `-` (some systems
  expect `*`). Ignored for the Slack flavor, which always uses `•`.
- **`Formatting.DefaultCodeBlockLanguage`** - default GFM code block language when class-based
  language markers are absent.

## `Links`

- **`Links.SmartHref`** - how to handle an `<a>` href.
  - `false` *(default)* - outputs `[{name}]({href}{title})` even if name and href are identical.
  - `true` - if name and href are equal, outputs just the `name` (with http/https and
    `tel:`/`mailto:` refinements). If the Uri is not well formed, markdown syntax is used anyway.
- **`Links.WhitelistedSchemes`** - schemes (without trailing colon) allowed for `<a>`/`<img>`.
  Others are bypassed. Empty (default) allows everything.

## `Tables`

- **`Tables.WithoutHeaderRow`** - handle a table without a header row.
  - `TableWithoutHeaderRowHandlingOption.Default` - first row is used as the header (default).
  - `TableWithoutHeaderRowHandlingOption.EmptyRow` - an empty header row is added.
- **`Tables.HeaderColumnSpans`** - handle table header columns with column spans. Default `true`.
- **`Tables.CellListHandling`** - how a list nested inside a table cell is rendered. A Markdown table
  cell cannot hold a real list, so the choice is between keeping the source HTML and flattening it.
  - `TableCellListHandlingOption.RawHtml` *(default)* - keep the list as raw HTML, exactly as it
    appeared in the source. Renders as a real list wherever HTML is allowed in cells, but carries
    the source's classes, inline styles and wrappers into the output.
  - `TableCellListHandlingOption.CleanHtml` - keep the list as HTML, minus the presentational noise
    (`class`, `style`, `data-*`, `<span>`/`<font>` wrappers, and a `<p>` that is a list item's only
    child). Still a real list. Also applies to a nested `<table>`.
  - `TableCellListHandlingOption.InlineText` - flatten to inline text: one item per line separated by
    `<br>`, each prefixed with its bullet or number. Lossy, but free of HTML. See
    [Table cells](/preprocessing#table-cells).

snippet: sample_cell_list_cleanhtml

## `Tags`

- **`Tags.Unknown`** - handle unknown tags.
  - `UnknownTagsOption.PassThrough` - include the tag plus text (default).
  - `UnknownTagsOption.Drop` - drop the tag and its content.
  - `UnknownTagsOption.Bypass` - ignore the tag but convert its content.
  - `UnknownTagsOption.Raise` - raise an error.

  `time`, `data`, `bdi` and `bdo` change nothing visible, so they are not treated as unknown:
  flavors that keep raw HTML (CommonMark, GitHub, MultiMarkdown) pass them through, and the
  others keep only their text. Add one to `Tags.PassThrough` to keep it as HTML everywhere.
- **`Tags.Replacer`** - optional markdown wrappers for unknown tags. Key = tag name, value =
  prefix/suffix wrapper. Example: `{ ["u"] = "*" }`.
- **`Tags.Aliases`** - treat a tag as another tag. Example: `{ ["u"] = "em" }`.
- **`Tags.PassThrough`** - tags to pass through as-is without processing.

## `Images`

- **`Images.Base64Handling`** - how base64-encoded images (inline data URIs) are handled.
  - `Base64ImageHandling.Include` - include as-is (default).
  - `Base64ImageHandling.Skip` - ignore them entirely.
  - `Base64ImageHandling.SaveToFile` - save to disk and reference the path. Requires
    `Images.Base64Directory`.
- **`Images.Base64Directory`** - directory to save images to when `Base64Handling` is `SaveToFile`.
- **`Images.Base64FileName`** - `Func<int, string, string>` generating a filename (without
  extension) from the image index and MIME type. Defaults to `image_0`, `image_1`, …
- **`Images.LazySrcFallback`** - when enabled, an `<img>` whose `src` is empty or a `data:`
  placeholder falls back to the first usable URL in `Images.LazySourceAttributes`. Default `false`.
- **`Images.LazySourceAttributes`** - ordered attributes consulted (first usable wins). Defaults to
  `data-src`, `data-original`, `data-lazy-src`, `data-srcset`, `data-original-src`.

### Base64 image examples

snippet: sample_base64

## `Html`

HTML pre-filtering (v6 Markdown DOM path).

- **`Html.ExcludeSelectors`** - CSS selectors whose matching elements are removed before conversion.
- **`Html.ElementFilters`** - predicate filters; an element for which any predicate returns true is
  removed.

snippet: sample_html_filters

- **`Html.IncludeShadowDom`** - convert declarative shadow DOM content (`<template
  shadowrootmode>`) as part of the page. Default `false`.

Since 6.5.0 the parser attaches `<template shadowrootmode>` as a shadow root, as browsers do, so its
content is left out of the output; only the host's ordinary children are converted. Earlier versions
copied the whole `<template>` through as raw HTML (or dropped it when unknown tags are bypassed).
Turn `IncludeShadowDom` on to convert that content to Markdown, placed where a browser shows it: the
shadow tree replaces the host's children, each `<slot>` takes the children assigned to it (or its
fallback content), and children no slot takes are left out. Closed and nested shadow roots are
included, and `Preprocess` steps see the composed content.

snippet: sample_include_shadow_dom

## `Preprocess`

An ordered pipeline of transformations applied to the source HTML before conversion: removing
elements, renaming or replacing them, stripping styles and scripts, rewriting URLs and more. Steps
run in the order they are added, before the `Html` filters above. See
[HTML Preprocessing](/preprocessing) for the full reference.

snippet: sample_preprocess
