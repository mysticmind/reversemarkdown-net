namespace ReverseMarkdown.Readability.Test;

public class CodeBlockTests
{
    private static readonly Converter GitHub = new(new Config { Flavor = Config.MarkdownFlavor.GitHub });

    private const string Filler =
        "<p>This paragraph is here so that the article has enough ordinary prose to be chosen as the main content of the page.</p>";

    // The converter writes Environment.NewLine (CRLF on Windows); expectations use "\n".
    private static string Extract(string body) =>
        GitHub.ExtractMainContent($"<html><body><article>{Filler}{body}<p>And the article continues after the code.</p></article></body></html>").Markdown.ReplaceLineEndings("\n");

    [Fact]
    public void Line_number_spans_are_dropped()
    {
        var markdown = Extract("""
            <div class="highlight"><pre><span class="lineno">1</span><span class="kn">import</span> os
            <span class="lineno">2</span><span class="kn">import</span> sys</pre></div>
            """);

        Assert.Contains("```\nimport os\nimport sys\n```", markdown);
    }

    [Fact]
    public void Gutter_table_keeps_only_the_code_cell()
    {
        var markdown = Extract("""
            <figure class="highlight cpp"><table><tr>
            <td class="gutter"><pre><span class="line">1</span><br><span class="line">2</span><br></pre></td>
            <td class="code"><pre><span class="line">int x = 1;</span><br><span class="line">return x;</span><br></pre></td>
            </tr></table></figure>
            """);

        Assert.Contains("```cpp\nint x = 1;\nreturn x;\n```", markdown);
    }

    [Fact]
    public void A_number_only_column_is_a_gutter_whatever_its_class()
    {
        var markdown = Extract("""
            <table class="lntable"><tr><td class="lntd"><pre><code><span class="lnt">1
            </span><span class="lnt">2
            </span></code></pre></td><td class="lntd"><pre><code class="language-go" data-lang="go">a := 1
            b := 2</code></pre></td></tr></table>
            """);

        Assert.Contains("```go\na := 1\nb := 2\n```", markdown);
    }

    [Fact]
    public void Counting_first_children_are_a_positional_gutter()
    {
        var markdown = Extract("""
            <pre><div class="row"><span class="n">1</span><div>alpha</div></div><div class="row"><span class="n">2</span><div>beta</div></div></pre>
            """);

        Assert.Contains("```\nalpha\nbeta\n```", markdown);
    }

    [Fact]
    public void Toolbar_label_and_copy_button_do_not_leak()
    {
        var markdown = Extract("""
            <div class="code-block"><div class="toolbar"><span>python</span><button>Copy</button></div>
            <pre><code>print("hi")</code></pre></div>
            """);

        Assert.Contains("```python\nprint(\"hi\")\n```", markdown);
        Assert.DoesNotContain("Copy", markdown);
    }

    [Fact]
    public void Whitespace_and_indentation_inside_code_survive()
    {
        var markdown = Extract("""
            <pre><code class="language-js"><span>if</span><span> </span><span>(x)</span><span> </span><span>{</span>
            <span>    </span><span>run();</span>
            <span>}</span></code></pre>
            """);

        Assert.Contains("```js\nif (x) {\n    run();\n}\n```", markdown);
    }

    [Fact]
    public void Code_lines_as_blocks_become_newlines()
    {
        var markdown = Extract("""
            <pre><div class="cm-content"><div class="cm-line">first()</div><div class="cm-line">second()</div></div></pre>
            """);

        Assert.Contains("```\nfirst()\nsecond()\n```", markdown);
    }

    [Fact]
    public void A_pre_in_a_table_cell_keeps_the_rest_of_the_row()
    {
        var markdown = Extract("""
            <table><tr><td><pre>typedef int size_t;</pre></td><td>(since C++17)</td></tr></table>
            """);

        Assert.Contains("(since C++17)", markdown);
        Assert.Contains("typedef int size_t;", markdown);
    }
}
