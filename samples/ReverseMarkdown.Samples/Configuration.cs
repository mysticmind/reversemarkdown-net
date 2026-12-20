using System;
using ReverseMarkdown;

namespace Samples;

public static class Configuration
{
    public static void Base64()
    {
        #region sample_base64
        // Skip base64 images
        var skip = new Config { Images = { Base64Handling = Config.Base64ImageHandling.Skip } };

        // Save base64 images to disk
        var save = new Config
        {
            Images =
            {
                Base64Handling = Config.Base64ImageHandling.SaveToFile,
                Base64Directory = "/path/to/images",
                Base64FileName = (index, mime) => $"image_{index}",
            },
        };
        #endregion
        _ = (skip, save);
    }

    public static string CellListsAsText()
    {
        #region sample_cell_list_handling
        // A Markdown table cell cannot hold a real list, so by default the source HTML is kept.
        // InlineText flattens it instead: one item per line, separated by <br>.
        var config = new Config
        {
            Tables = { CellListHandling = Config.TableCellListHandlingOption.InlineText },
        };

        var markdown = new Converter(config).Convert(
            "<table><tr><th>Steps</th></tr><tr><td>" +
            "<ol><li><strong>Submit</strong> the request</li><li>Wait for approval</li></ol>" +
            "</td></tr></table>");
        // | Steps |
        // | --- |
        // | 1. **Submit** the request<br>2. Wait for approval |
        #endregion
        return markdown;
    }

    public static string CellListsAsCleanHtml()
    {
        #region sample_cell_list_cleanhtml
        // Keep the list as a real list, but drop the markup that means nothing without the
        // source stylesheet.
        var config = new Config
        {
            Tables = { CellListHandling = Config.TableCellListHandlingOption.CleanHtml },
        };

        var markdown = new Converter(config).Convert(
            "<table><tr><th>Steps</th></tr><tr><td>" +
            "<ol class=\"customList\"><li><p class=\"noSpacing\">" +
            "<span style=\"font-size:17px\">Submit the request</span></p></li></ol></td></tr></table>");
        // | Steps |
        // | --- |
        // | <ol><li>Submit the request</li></ol> |
        #endregion
        return markdown;
    }

    public static void HtmlFilters()
    {
        #region sample_html_filters
        var config = new Config();
        config.Html.ExcludeSelectors.Add("div.advertisement, aside.related");
        config.Html.ElementFilters.Add(el => el.ClassList.Contains("tracking"));
        #endregion
        _ = config;
    }

    public static string FrontMatter()
    {
        #region sample_front_matter
        var config = new Config { FrontMatter = true };

        var markdown = new Converter(config).Convert(
            "<html><head><title>Release notes</title>" +
            "<meta name=\"keywords\" content=\"release, changelog\"></head>" +
            "<body><p>What changed.</p></body></html>");
        // ---
        // title: "Release notes"
        // keywords:
        //   - "release"
        //   - "changelog"
        // ---
        //
        // What changed.
        #endregion
        return markdown;
    }

    public static string IncludeShadowDom()
    {
        #region sample_include_shadow_dom
        var config = new Config { Html = { IncludeShadowDom = true } };

        var markdown = new Converter(config).Convert(
            "<div><template shadowrootmode=\"open\">" +
            "<h2>Card title</h2><slot></slot></template>" +
            "<p>Slotted text</p></div>");
        // ## Card title
        //
        // Slotted text
        #endregion
        return markdown;
    }

    public static string FrontMatterFields()
    {
        #region sample_front_matter_fields
        var converter = new Converter();
        var document = converter.Parse("<p>What changed.</p>");

        document.Meta.FrontMatter.Add(new("title", "Release notes"));
        document.Meta.FrontMatter.Add(new("date", new DateTime(2026, 12, 20)));
        document.Meta.FrontMatter.Add(new("draft", false));

        var markdown = converter.Render(document);
        // ---
        // title: "Release notes"
        // date: "2026-12-20T00:00:00.0000000"
        // draft: false
        // ---
        //
        // What changed.
        #endregion
        return markdown;
    }
}
