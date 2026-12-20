using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ReverseMarkdown.Writers.FrontMatter;

// Writes a front matter block for MdDocumentMeta.FrontMatter. One implementation per format; only
// YAML exists today, and a TOML or JSON format would be another implementation selected by a Config
// option.
internal interface IFrontMatterFormat
{
    // Appends the block and returns true, or appends nothing and returns false when no entry has a
    // value. Lines end in '\n'; the converter applies the configured line ending afterwards.
    bool Write(StringBuilder output, IEnumerable<KeyValuePair<string, object?>> entries);
}

// YAML between "---" lines. Strings are always double-quoted, so titles with colons, quotes or a
// leading '#' stay valid YAML; numbers and booleans are plain, dates are ISO 8601, and any other
// sequence becomes a list.
internal sealed class YamlFrontMatter : IFrontMatterFormat
{
    public static readonly YamlFrontMatter Instance = new();

    private const string Newline = "\n";

    public bool Write(StringBuilder output, IEnumerable<KeyValuePair<string, object?>> entries)
    {
        var yaml = new StringBuilder();
        foreach (var pair in entries)
        {
            if (pair.Value is not null && !string.IsNullOrWhiteSpace(pair.Key))
            {
                AppendEntry(yaml, pair.Key, pair.Value, Newline);
            }
        }

        if (yaml.Length == 0)
        {
            return false;
        }

        output.Append("---").Append(Newline).Append(yaml).Append("---").Append(Newline);
        return true;
    }

    private static void AppendEntry(StringBuilder yaml, string key, object value, string newline)
    {
        AppendKey(yaml, key.Trim());
        yaml.Append(':');

        if (value is IEnumerable sequence and not string)
        {
            var any = false;
            foreach (var item in sequence)
            {
                if (item is null)
                {
                    continue;
                }

                yaml.Append(newline).Append("  - ");
                AppendScalar(yaml, item);
                any = true;
            }

            if (!any)
            {
                yaml.Append(" []");
            }

            yaml.Append(newline);
            return;
        }

        yaml.Append(' ');
        AppendScalar(yaml, value);
        yaml.Append(newline);
    }

    private static void AppendKey(StringBuilder yaml, string key)
    {
        if (IsPlainKey(key))
        {
            yaml.Append(key);
        }
        else
        {
            AppendQuoted(yaml, key);
        }
    }

    private static bool IsPlainKey(string key)
    {
        if (key.Length == 0 || !(char.IsLetter(key[0]) || key[0] == '_'))
        {
            return false;
        }

        foreach (var c in key)
        {
            if (!(c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '-')))
            {
                return false;
            }
        }

        return true;
    }

    private static void AppendScalar(StringBuilder yaml, object value)
    {
        switch (value)
        {
            case bool b:
                yaml.Append(b ? "true" : "false");
                break;
            case byte or sbyte or short or ushort or int or uint or long or ulong or decimal:
                yaml.Append(((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
                break;
            case float or double:
                var d = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                var number = d.ToString("R", CultureInfo.InvariantCulture);
                // NaN and infinities have no plain YAML spelling that every reader accepts.
                if (double.IsNaN(d) || double.IsInfinity(d))
                {
                    AppendQuoted(yaml, number);
                }
                else
                {
                    yaml.Append(number);
                }

                break;
            case DateTimeOffset dto:
                AppendQuoted(yaml, dto.ToString("o", CultureInfo.InvariantCulture));
                break;
            case DateTime dt:
                AppendQuoted(yaml, dt.ToString("o", CultureInfo.InvariantCulture));
                break;
            default:
                AppendQuoted(yaml, Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
                break;
        }
    }

    // YAML double-quoted scalars use the same escapes as JSON strings.
    private static void AppendQuoted(StringBuilder yaml, string text)
    {
        yaml.Append('"');
        foreach (var c in text)
        {
            switch (c)
            {
                case '"': yaml.Append("\\\""); break;
                case '\\': yaml.Append("\\\\"); break;
                case '\n': yaml.Append("\\n"); break;
                case '\r': yaml.Append("\\r"); break;
                case '\t': yaml.Append("\\t"); break;
                default:
                    if (char.IsControl(c))
                    {
                        yaml.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        yaml.Append(c);
                    }

                    break;
            }
        }

        yaml.Append('"');
    }
}
