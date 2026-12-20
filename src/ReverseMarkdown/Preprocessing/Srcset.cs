using System;
using System.Collections.Generic;

namespace ReverseMarkdown.Preprocessing;

// Parses a srcset value the way the HTML spec does. A URL runs to the next whitespace, so commas
// inside it (data: URIs, CDN transforms such as "w_300,c_fill") are part of the URL. A comma ends a
// candidate only right after its URL ("a.png,") or after its descriptors, outside parentheses.
internal static class Srcset
{
    public static List<(string Url, string Descriptor)> Parse(string srcset)
    {
        var candidates = new List<(string Url, string Descriptor)>();
        var i = 0;
        while (true)
        {
            while (i < srcset.Length && (IsSpace(srcset[i]) || srcset[i] == ','))
            {
                i++;
            }

            if (i >= srcset.Length)
            {
                return candidates;
            }

            var start = i;
            while (i < srcset.Length && !IsSpace(srcset[i]))
            {
                i++;
            }

            var url = srcset.Substring(start, i - start);
            var descriptor = "";
            if (url.EndsWith(",", StringComparison.Ordinal))
            {
                url = url.TrimEnd(',');
            }
            else
            {
                var descriptorStart = i;
                var depth = 0;
                while (i < srcset.Length && (srcset[i] != ',' || depth > 0))
                {
                    if (srcset[i] == '(')
                    {
                        depth++;
                    }
                    else if (srcset[i] == ')' && depth > 0)
                    {
                        depth--;
                    }

                    i++;
                }

                descriptor = srcset.Substring(descriptorStart, i - descriptorStart).Trim();
            }

            if (url.Length > 0)
            {
                candidates.Add((url, descriptor));
            }
        }
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f';
}
