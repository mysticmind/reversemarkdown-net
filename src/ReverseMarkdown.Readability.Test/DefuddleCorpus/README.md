# Defuddle fixture corpus

These fixtures come from [Defuddle](https://github.com/kepano/defuddle) (MIT, Copyright (c) 2025
Steph Ango; see `LICENSE` in this folder), the extractor behind Obsidian Web Clipper, at commit
`aabdc31` (version 0.19.13).

- `fixtures/*.html`: the input pages, unchanged.
- `expected/*.md`: Defuddle's expected output: a JSON metadata block, then Markdown.

## Which fixtures are here

All 250 fixtures that have an expected output. Most are synthetic or anonymized. Some are
snapshots of real pages (for example essays, blog posts, documentation and Wikipedia articles),
included in Defuddle's repository for testing. Those pages remain the work of their original
authors and publishers; they are kept here unchanged, as test data only, the same way Defuddle
uses them.

## How they are scored

Defuddle converts to Markdown with Turndown and ReverseMarkdown has its own writers, so the two
outputs differ in formatting by design and are not compared character by character. Instead,
`DefuddleCorpusTests` compares the words of the visible text (precision, recall, F1) and checks
title, author and published date.

`baseline.json` records each fixture's score. The test is a ratchet: it fails when a fixture's F1
drops below its baseline, or when a metadata field that matched stops matching. When a change
improves results, raise the baseline:

```bash
REVERSEMARKDOWN_UPDATE_BASELINE=1 dotnet test src/ReverseMarkdown.Readability.Test -f net10.0 --filter DefuddleCorpus
```

Review the diff of `baseline.json` before committing it: every changed line is a fixture whose
result moved.
