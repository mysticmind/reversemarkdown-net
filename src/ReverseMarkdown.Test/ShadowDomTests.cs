using Xunit;

namespace ReverseMarkdown.Test
{
    public class ShadowDomTests
    {
        private static Converter Make(bool include, Config.MarkdownFlavor flavor = Config.MarkdownFlavor.GitHub) =>
            new(new Config
            {
                Flavor = flavor,
                CommonMarkPassThroughHtmlBlocks = false,
                Html = { IncludeShadowDom = include },
                Formatting = { OutputLineEnding = "\n" },
            });

        private const string Card =
            "<div><template shadowrootmode=\"open\"><h2>Card title</h2><slot></slot></template>" +
            "<p>Slotted text</p></div>";

        [Fact]
        public void Shadow_content_is_left_out_by_default() =>
            Assert.Equal("Slotted text", Make(include: false).Convert(Card));

        [Theory]
        [InlineData(Config.MarkdownFlavor.Default)]
        [InlineData(Config.MarkdownFlavor.GitHub)]
        [InlineData(Config.MarkdownFlavor.CommonMark)]
        public void Shadow_content_is_converted_when_included(Config.MarkdownFlavor flavor) =>
            Assert.Equal("## Card title\n\nSlotted text", Make(include: true, flavor).Convert(Card));

        [Fact]
        public void Named_slots_take_their_children_in_shadow_order() =>
            Assert.Equal(
                "## Title\n\nBody one\n\nBody two\n\nFooter",
                Make(include: true, Config.MarkdownFlavor.Default).Convert(
                    "<div><template shadowrootmode=\"open\"><h2><slot name=\"title\"></slot></h2>" +
                    "<slot></slot><p><slot name=\"footer\"></slot></p></template>" +
                    "<span slot=\"footer\">Footer</span><p>Body one</p>" +
                    "<span slot=\"title\">Title</span><p>Body two</p></div>"));

        [Fact]
        public void Slot_fallback_is_used_when_nothing_is_assigned() =>
            Assert.Equal(
                "Fallback **text**",
                Make(include: true, Config.MarkdownFlavor.Default).Convert(
                    "<div><template shadowrootmode=\"open\"><p><slot name=\"missing\">Fallback <b>text</b></slot></p></template></div>"));

        [Fact]
        public void Children_no_slot_takes_are_dropped_as_in_a_browser() =>
            Assert.Equal(
                "Shadow only",
                Make(include: true).Convert(
                    "<div><template shadowrootmode=\"open\"><p>Shadow only</p></template><p>Never shown</p></div>"));

        [Fact]
        public void Closed_shadow_roots_are_included() =>
            Assert.Equal(
                "Closed content",
                Make(include: true).Convert(
                    "<div><template shadowrootmode=\"closed\"><p>Closed content</p></template></div>"));

        [Fact]
        public void Nested_shadow_roots_compose() =>
            Assert.Equal(
                "Outer\n\nInner\n\nLight",
                Make(include: true).Convert(
                    "<div><template shadowrootmode=\"open\"><p>Outer</p>" +
                    "<section><template shadowrootmode=\"open\"><p>Inner</p><slot></slot></template><slot></slot></section>" +
                    "</template><p>Light</p></div>"));

        [Fact]
        public void Preprocess_steps_see_the_shadow_content()
        {
            var config = new Config
            {
                Html = { IncludeShadowDom = true },
                Formatting = { OutputLineEnding = "\n" },
            };
            config.Preprocess.Remove(".ad");

            Assert.Equal(
                "Kept",
                new Converter(config).Convert(
                    "<div><template shadowrootmode=\"open\"><p>Kept</p><p class=\"ad\">Ad</p></template></div>"));
        }

        [Fact]
        public void IncludeShadowDom_sample() =>
            Assert.Equal("## Card title\n\nSlotted text", Samples.Configuration.IncludeShadowDom().Replace("\r\n", "\n"));
    }
}
