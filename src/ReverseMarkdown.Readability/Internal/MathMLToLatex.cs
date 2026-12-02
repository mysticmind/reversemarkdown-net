using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AngleSharp.Dom;

namespace ReverseMarkdown.Readability.Internal;

// Converts presentation MathML to LaTeX, for pages that ship MathML without a TeX source. Covers
// the elements that make up everyday formulas: tokens, rows, sub- and superscripts, fractions,
// roots, accents, under/over scripts, fences and tables. Unknown elements fall back to their
// children, so a formula degrades to its text rather than disappearing.
internal static class MathMLToLatex
{
    private static readonly Dictionary<string, string> Symbols = new(StringComparer.Ordinal)
    {
        ["×"] = @"\times", ["÷"] = @"\div", ["±"] = @"\pm", ["∓"] = @"\mp",
        ["⋅"] = @"\cdot", ["·"] = @"\cdot", ["∗"] = "*", ["−"] = "-",
        ["≤"] = @"\leq", ["≥"] = @"\geq", ["≠"] = @"\neq", ["≈"] = @"\approx",
        ["≡"] = @"\equiv", ["∼"] = @"\sim", ["∝"] = @"\propto", ["≪"] = @"\ll", ["≫"] = @"\gg",
        ["→"] = @"\rightarrow", ["←"] = @"\leftarrow", ["↔"] = @"\leftrightarrow",
        ["⇒"] = @"\Rightarrow", ["⇐"] = @"\Leftarrow", ["⇔"] = @"\Leftrightarrow", ["↦"] = @"\mapsto",
        ["∑"] = @"\sum", ["∏"] = @"\prod", ["∫"] = @"\int", ["∮"] = @"\oint",
        ["∞"] = @"\infty", ["∂"] = @"\partial", ["∇"] = @"\nabla",
        ["∀"] = @"\forall", ["∃"] = @"\exists", ["∈"] = @"\in", ["∉"] = @"\notin",
        ["⊂"] = @"\subset", ["⊆"] = @"\subseteq", ["⊃"] = @"\supset", ["⊇"] = @"\supseteq",
        ["∪"] = @"\cup", ["∩"] = @"\cap", ["∅"] = @"\emptyset", ["¬"] = @"\neg",
        ["∧"] = @"\wedge", ["∨"] = @"\vee", ["…"] = @"\ldots", ["⋯"] = @"\cdots",
        ["⋮"] = @"\vdots", ["⋱"] = @"\ddots", ["′"] = "'", ["∘"] = @"\circ",
        ["⁡"] = "", ["⁢"] = "", ["⁣"] = ",", ["⁤"] = "+",
        ["⟨"] = @"\langle", ["⟩"] = @"\rangle", ["⌊"] = @"\lfloor", ["⌋"] = @"\rfloor",
        ["⌈"] = @"\lceil", ["⌉"] = @"\rceil", ["{"] = @"\{", ["}"] = @"\}",
        ["‖"] = @"\|", ["ℏ"] = @"\hbar", ["ℓ"] = @"\ell",
        ["α"] = @"\alpha", ["β"] = @"\beta", ["γ"] = @"\gamma", ["δ"] = @"\delta",
        ["ε"] = @"\epsilon", ["ϵ"] = @"\epsilon", ["ζ"] = @"\zeta", ["η"] = @"\eta",
        ["θ"] = @"\theta", ["ϑ"] = @"\vartheta", ["ι"] = @"\iota", ["κ"] = @"\kappa",
        ["λ"] = @"\lambda", ["μ"] = @"\mu", ["ν"] = @"\nu", ["ξ"] = @"\xi",
        ["π"] = @"\pi", ["ρ"] = @"\rho", ["σ"] = @"\sigma", ["ς"] = @"\varsigma",
        ["τ"] = @"\tau", ["υ"] = @"\upsilon", ["φ"] = @"\phi", ["ϕ"] = @"\phi",
        ["χ"] = @"\chi", ["ψ"] = @"\psi", ["ω"] = @"\omega",
        ["Γ"] = @"\Gamma", ["Δ"] = @"\Delta", ["Θ"] = @"\Theta", ["Λ"] = @"\Lambda",
        ["Ξ"] = @"\Xi", ["Π"] = @"\Pi", ["Σ"] = @"\Sigma", ["Υ"] = @"\Upsilon",
        ["Φ"] = @"\Phi", ["Ψ"] = @"\Psi", ["Ω"] = @"\Omega",
        ["ℝ"] = @"\mathbb{R}", ["ℕ"] = @"\mathbb{N}", ["ℤ"] = @"\mathbb{Z}",
        ["ℚ"] = @"\mathbb{Q}", ["ℂ"] = @"\mathbb{C}",
    };

    private static readonly Dictionary<string, string> Accents = new(StringComparer.Ordinal)
    {
        ["→"] = @"\vec", ["⃗"] = @"\vec", ["~"] = @"\tilde", ["˜"] = @"\tilde", ["̃"] = @"\tilde",
        ["^"] = @"\hat", ["ˆ"] = @"\hat", ["̂"] = @"\hat", ["¯"] = @"\overline", ["‾"] = @"\overline",
        ["̅"] = @"\overline", ["_"] = @"\overline", ["˙"] = @"\dot", ["̇"] = @"\dot", ["¨"] = @"\ddot",
        ["̈"] = @"\ddot", ["⏞"] = @"\overbrace", ["⏟"] = @"\underbrace", ["ˇ"] = @"\check",
        ["˘"] = @"\breve",
    };

    private static readonly HashSet<string> Functions = new(StringComparer.Ordinal)
    {
        "sin", "cos", "tan", "cot", "sec", "csc", "arcsin", "arccos", "arctan", "sinh", "cosh", "tanh",
        "log", "ln", "exp", "lim", "max", "min", "sup", "inf", "det", "dim", "ker", "deg", "gcd", "arg",
    };

    public static string Convert(IElement math) => Clean(Node(math));

    private static string Node(INode node)
    {
        if (node.NodeType == NodeType.Text)
        {
            return Token(node.TextContent.Trim());
        }

        if (node is not IElement element)
        {
            return "";
        }

        var children = element.Children.ToList();
        string Child(int i) => i < children.Count ? Group(Node(children[i])) : "{}";

        switch (element.LocalName)
        {
            case "semantics":
                return children.Count > 0 ? Node(children[0]) : "";
            case "annotation":
            case "annotation-xml":
            case "mspace":
            case "mphantom":
            case "none":
            case "mprescripts":
                return "";
            case "mi":
                return Identifier(element);
            case "mn":
                return element.TextContent.Trim();
            case "mo":
                return Token(element.TextContent.Trim());
            case "mtext":
            {
                var text = element.TextContent;
                if (text.Trim().Length == 0)
                {
                    return " ";
                }

                // Punctuation such as the parentheses around an equation label needs no \text{}.
                return text.Any(char.IsLetterOrDigit) ? @"\text{" + text + "}" : Token(text.Trim());
            }
            case "msup":
                return Base(children, 0) + "^" + Child(1);
            case "msub":
                return Base(children, 0) + "_" + Child(1);
            case "msubsup":
                return Base(children, 0) + "_" + Child(1) + "^" + Child(2);
            case "mfrac":
                return @"\frac" + Braced(children, 0) + Braced(children, 1);
            case "msqrt":
                return @"\sqrt{" + Row(children) + "}";
            case "mroot":
                return @"\sqrt[" + (children.Count > 1 ? Node(children[1]) : "") + "]" + Braced(children, 0);
            case "mover":
                return Over(children, element);
            case "munder":
                return Under(children);
            case "munderover":
                return Base(children, 0) + "_" + Child(1) + "^" + Child(2);
            case "mfenced":
            {
                var open = element.GetAttribute("open") ?? "(";
                var close = element.GetAttribute("close") ?? ")";
                var separator = element.GetAttribute("separators") ?? ",";
                return @"\left" + Fence(open) + string.Join(separator.Length > 0 ? separator.Substring(0, 1) : "", children.Select(Node)) + @"\right" + Fence(close);
            }
            case "mtable":
            {
                // One row (often a \tag{}ged equation) is just that equation. Several rows are an
                // aligned system, unless brackets around the table make it a matrix.
                if (children.Count == 1)
                {
                    return Node(children[0]);
                }

                var environment = InsideBrackets(element) ? "matrix" : "aligned";
                return @"\begin{" + environment + "}" + string.Join(@" \\ ", children.Select(Node)) + @"\end{" + environment + "}";
            }
            case "mtr":
                return string.Join(" & ", children.Select(Node));
            case "mlabeledtr":
                // The first cell is the equation label; it goes after the equation.
                return string.Join(" & ", children.Skip(1).Select(Node)) + (children.Count > 0 ? " " + Node(children[0]) : "");
            case "mtd":
                return Row(children);
            case "menclose":
                return (element.GetAttribute("notation") ?? "").Contains("box") ? @"\boxed{" + Row(children) + "}" : Row(children);
            default:
                // math, mrow, mstyle, mpadded, merror and anything unknown: the children in order.
                return children.Count == 0 ? Token(element.TextContent.Trim()) : Row(children);
        }
    }

    private static bool InsideBrackets(IElement table)
    {
        var parent = table.ParentElement;
        if (parent is null)
        {
            return false;
        }

        if (parent.LocalName == "mfenced")
        {
            return true;
        }

        var siblings = parent.Children.ToList();
        var index = siblings.IndexOf(table);
        return index > 0 && index < siblings.Count - 1 &&
               siblings[index - 1].LocalName == "mo" && siblings[index - 1].TextContent.Trim() is "(" or "[" or "|" or "{" or "\u2016";
    }

    private static string Row(List<IElement> children)
    {
        var builder = new StringBuilder();
        foreach (var child in children)
        {
            var part = Node(child);
            // Keep command names from running into the next letter: \alpha x, not \alphax.
            if (builder.Length > 0 && part.Length > 0 && char.IsLetter(part[0]) && EndsWithCommand(builder))
            {
                builder.Append(' ');
            }

            builder.Append(part);
        }

        return builder.ToString();
    }

    private static bool EndsWithCommand(StringBuilder builder)
    {
        var i = builder.Length - 1;
        while (i >= 0 && char.IsLetter(builder[i]))
        {
            i--;
        }

        return i >= 0 && i < builder.Length - 1 && builder[i] == '\\';
    }

    private static string Base(List<IElement> children, int index)
    {
        if (index >= children.Count)
        {
            return "{}";
        }

        var text = Node(children[index]);
        // A single token or command needs no braces; anything longer does: {(a+b)}^2.
        return IsAtom(text) ? text : "{" + text + "}";
    }

    private static string Braced(List<IElement> children, int index) =>
        "{" + (index < children.Count ? Node(children[index]) : "") + "}";

    private static string Group(string text) => IsAtom(text) && text.Length == 1 ? text : "{" + text + "}";

    private static bool IsAtom(string text) =>
        text.Length == 1 ||
        (text.Length > 1 && text[0] == '\\' && text.Skip(1).All(char.IsLetter)) ||
        (text.Length > 1 && text.All(char.IsDigit));

    private static string Over(List<IElement> children, IElement element)
    {
        if (children.Count < 2)
        {
            return Row(children);
        }

        var accent = children[1].TextContent.Trim();
        if (Accents.TryGetValue(accent, out var command))
        {
            return command + "{" + Node(children[0]) + "}";
        }

        var baseText = Node(children[0]);
        if (baseText is @"\sum" or @"\prod" or @"\int" or @"\lim")
        {
            return baseText + "^" + Group(Node(children[1]));
        }

        return @"\overset{" + Node(children[1]) + "}{" + baseText + "}";
    }

    private static string Under(List<IElement> children)
    {
        if (children.Count < 2)
        {
            return Row(children);
        }

        var under = children[1].TextContent.Trim();
        if (Accents.TryGetValue(under, out var command) && command is @"\underbrace")
        {
            return command + "{" + Node(children[0]) + "}";
        }

        var baseText = Node(children[0]);
        if (baseText is @"\sum" or @"\prod" or @"\int" or @"\lim" or @"\max" or @"\min" or @"\sup" or @"\inf")
        {
            return baseText + "_" + Group(Node(children[1]));
        }

        return @"\underset{" + Node(children[1]) + "}{" + baseText + "}";
    }

    private static string Identifier(IElement element)
    {
        var text = element.TextContent.Trim();
        var token = Token(text);
        if (Functions.Contains(text))
        {
            return @"\" + text;
        }

        var variant = element.GetAttribute("mathvariant");
        return variant switch
        {
            "bold" or "bold-italic" => @"\mathbf{" + token + "}",
            "double-struck" => @"\mathbb{" + token + "}",
            "script" => @"\mathcal{" + token + "}",
            "fraktur" => @"\mathfrak{" + token + "}",
            "normal" when text.Length > 1 => @"\mathrm{" + token + "}",
            _ => token,
        };
    }

    private static string Token(string text)
    {
        if (text.Length == 0)
        {
            return "";
        }

        if (Symbols.TryGetValue(text, out var symbol))
        {
            return symbol;
        }

        if (text.Length > 1 && text.Any(c => Symbols.ContainsKey(c.ToString())))
        {
            var builder = new StringBuilder();
            foreach (var c in text)
            {
                builder.Append(Symbols.TryGetValue(c.ToString(), out var s) ? (s.StartsWith(@"\", StringComparison.Ordinal) ? s + " " : s) : c.ToString());
            }

            return builder.ToString().TrimEnd();
        }

        return text is "#" or "%" or "&" or "$" ? @"\" + text : text;
    }

    private static string Fence(string fence) => fence switch
    {
        "" => ".",
        "{" => @"\{",
        "}" => @"\}",
        "⟨" => @"\langle",
        "⟩" => @"\rangle",
        "|" or "∣" => "|",
        "‖" => @"\|",
        _ => fence,
    };

    private static string Clean(string latex)
    {
        var builder = new StringBuilder(latex.Length);
        var space = false;
        foreach (var c in latex)
        {
            if (char.IsWhiteSpace(c))
            {
                space = builder.Length > 0;
                continue;
            }

            if (space)
            {
                builder.Append(' ');
                space = false;
            }

            builder.Append(c);
        }

        return builder.ToString();
    }
}
