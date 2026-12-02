---
title: Configuration
site: ExampleTool Docs
language: en
description: How to configure ExampleTool with a file or environment variables.
domain: docs.example.dev
source: Candidate
words: 69
---

ExampleTool reads its settings from a configuration file, and any setting can be overridden with an environment variable. The file is optional; every setting has a sensible default.

## The configuration file

Create `exampletool.json` in your project root:

```json
{
  "output": "dist",
  "minify": true
}
```

## Environment variables

Each setting maps to an upper-case variable with an `EXAMPLETOOL_` prefix[^1].

| Setting | Variable | Default |
| --- | --- | --- |
| output | EXAMPLETOOL\_OUTPUT | dist |
| minify | EXAMPLETOOL\_MINIFY | false |

[^1]: Variables take precedence over the file.
