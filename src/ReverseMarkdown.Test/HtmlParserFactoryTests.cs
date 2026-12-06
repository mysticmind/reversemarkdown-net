using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AngleSharp.Dom;
using ReverseMarkdown.Helpers;
using Xunit;

namespace ReverseMarkdown.Test
{
    public class HtmlParserFactoryTests
    {
        // The converter's parser forwards attribute changes to AngleSharp's observer only for the
        // names that observer handles. If an AngleSharp upgrade adds a handler for a new name, this
        // fails until the name is added to the list, instead of the handler being skipped silently.
        [Fact]
        public void Watched_names_cover_every_name_AngleSharps_observer_handles()
        {
            var handled = HandledAttributeNames();

            Assert.NotEmpty(handled);
            Assert.Empty(handled.Except(HtmlParserFactory.WatchedAttributesObserver.Watched));
        }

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

        // Each handler DefaultAttributeObserver registers is a closure over the attribute name it
        // expects; read those names back from the registered closures.
        private static HashSet<string> HandledAttributeNames()
        {
            var observer = new DefaultAttributeObserver();
            var actions = (IEnumerable)typeof(DefaultAttributeObserver)
                .GetField("_actions", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(observer)!;

            var names = new HashSet<string>();
            foreach (System.Delegate action in actions)
            {
                var closure = action.Target!;
                var field = closure.GetType().GetField("expectedName",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
                names.Add((string)field.GetValue(closure)!);
            }

            return names;
        }
    }
}
