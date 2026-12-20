using AngleSharp.Dom;
using ReverseMarkdown.Helpers;
using Xunit;

namespace ReverseMarkdown.Test
{
    public class HtmlParserFactoryTests
    {
        // Attribute changes after parsing must still reach AngleSharp's attribute observer (the
        // class list) and the document's indexes (GetElementById).
        [Fact]
        public void Class_list_follows_a_later_class_change()
        {
            var document = HtmlParserFactory.Create().ParseDocument("<p class=\"a\">x</p>");
            var paragraph = document.QuerySelector("p")!;
            Assert.True(paragraph.ClassList.Contains("a"));

            paragraph.SetAttribute("class", "math display");

            Assert.True(paragraph.ClassList.Contains("math"));
            Assert.False(paragraph.ClassList.Contains("a"));
        }

        [Fact]
        public void Attributes_no_observer_handles_still_update()
        {
            var document = HtmlParserFactory.Create().ParseDocument("<p id=\"one\" data-x=\"1\">x</p>");
            var paragraph = document.QuerySelector("p")!;

            paragraph.SetAttribute("id", "two");
            paragraph.SetAttribute("data-x", "2");

            Assert.Same(paragraph, document.GetElementById("two"));
            Assert.Equal("2", paragraph.GetAttribute("data-x"));
        }
    }
}
