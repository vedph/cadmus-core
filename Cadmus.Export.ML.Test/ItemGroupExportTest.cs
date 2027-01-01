using Cadmus.Core;
using Cadmus.Export.ML.Renderers;
using Cadmus.Export.Renderers;
using Cadmus.General.Parts;
using Fusi.Tools.Data;
using Microsoft.Extensions.Logging;
using Proteus.Rendering;
using Proteus.Rendering.Filters;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

using XmlTextTreeRendererOptions =
    Cadmus.Export.ML.Renderers.XmlTextTreeRendererOptions;

namespace Cadmus.Export.ML.Test;

/// <summary>
/// Tests for the head and tail of items groups.
/// </summary>
public sealed class ItemGroupExportTest
{
    private const string HEAD = "[{item-group}:{item-title}";
    private const string TAIL = "{item-group}:{item-title}]";

    /// <summary>
    /// A minimal plain text renderer with group templates.
    /// </summary>
    private sealed class PlainRenderer : CadmusTextTreeRenderer
    {
        public PlainRenderer()
        {
            GroupHeadTemplate = HEAD;
            GroupTailTemplate = TAIL;
        }

        protected override string DoCadmusRender(
            TreeNode<ExportedSegment> tree, CadmusRendererContext context)
        {
            List<string?> texts = [];
            tree.Traverse(node =>
            {
                texts.Add(node.Data?.Text);
                return true;
            });
            return string.Concat(texts);
        }
    }

    /// <summary>
    /// Gets items from a string like <c>A:1 A:2 :3</c>, having group and
    /// title for each item. The title is also the item's text, unless it
    /// starts with <c>!</c>, which means that the item has no text part.
    /// </summary>
    private static IEnumerable<Item> GetItems(string items)
    {
        foreach (string[] gt in items.Split(' ').Select(s => s.Split(':')))
        {
            Item item = new()
            {
                Title = gt[1], Description = "", FacetId = "text",
                GroupId = gt[0].Length > 0 ? gt[0] : null,
                CreatorId = "zeus", UserId = "zeus", SortKey = gt[1]
            };
            if (!gt[1].StartsWith('!'))
            {
                TokenTextPart part = new()
                {
                    ItemId = item.Id, CreatorId = "zeus", UserId = "zeus",
                    RoleId = PartBase.BASE_TEXT_ROLE_ID
                };
                part.Lines.Add(new TextLine { Y = 1, Text = gt[1] });
                item.Parts.Add(part);
            }
            yield return item;
        }
    }

    private static Dictionary<string, string> Export(
        Func<string, ItemComposer> getComposer, string items, int times = 1,
        Action<Item>? prepare = null)
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "cadmus-group-" + Guid.NewGuid().ToString("N"));
        try
        {
            ItemComposer composer = getComposer(dir);
            composer.TextPartFlattener = new TokenTextPartFlattener();
            composer.TextTreeFilters = [new BlockLinearTextTreeFilter()];
            for (int i = 0; i < times; i++)
            {
                composer.Open();
                foreach (Item item in GetItems(items))
                {
                    prepare?.Invoke(item);
                    composer.Compose(item);
                }
                composer.Close();
            }
            return Directory.GetFiles(dir).ToDictionary(
                f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static ItemComposer GetTeiComposer(string dir,
        ICadmusTextTreeRenderer renderer)
    {
        FSTeiItemComposer composer = new() { TextTreeRenderer = renderer };
        composer.Configure(new FSTeiItemComposerOptions
        {
            OutputDirectory = dir, TextHead = "<<", TextTail = ">>"
        });
        return composer;
    }

    private sealed class ListLogger : ILogger
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId,
            TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    [Fact]
    public void Close_UnusedLayerKeys_Logged()
    {
        ListLogger logger = new();
        Export(dir =>
        {
            ItemComposer composer = GetTeiComposer(dir, new PlainRenderer());
            composer.Logger = logger;
            composer.LayerKeys = new HashSet<string>
            {
                "fr.it.vedph.comment", "fr.it.vedph.coment"
            };
            return composer;
        }, "A:1", 1, item => item.Parts.Add(
            new TokenTextLayerPart<CommentLayerFragment>()));

        Assert.Equal(["No layer found for key fr.it.vedph.coment"],
            logger.Messages);
    }

    [Theory]
    // a single group
    [InlineData("A:1", "[A:11A:1]")]
    [InlineData("A:1 A:2", "[A:112A:2]")]
    // more groups: the tail has the data of its own group
    [InlineData("A:1 A:2 B:3", "[A:112A:2][B:33B:3]")]
    [InlineData("A:1 B:2 A:3", "[A:11A:1][B:22B:2][A:33A:3]")]
    // items without group
    [InlineData("A:1 :2 :3 B:4", "[A:11A:1]23[B:44B:4]")]
    [InlineData(":1 A:2", "1[A:22A:2]")]
    [InlineData(":1 :2", "12")]
    // items which are not rendered
    [InlineData("A:!1 A:2", "[A:22A:2]")]
    [InlineData("A:1 A:!2", "[A:11A:1]")]
    [InlineData("A:1 B:!2 C:3", "[A:11A:1][C:33C:3]")]
    [InlineData("A:1 B:!2", "[A:11A:1]")]
    [InlineData("A:1 B:!2 A:3", "[A:11A:1][A:33A:3]")]
    public void Compose_Groups_HeadAndTail(string items, string expected)
    {
        // the composer can be reused
        foreach (int times in new[] { 1, 2 })
        {
            Dictionary<string, string> files = Export(
                dir => GetTeiComposer(dir, new PlainRenderer()), items, times);

            // no other file, and the last tail comes before that of the text
            KeyValuePair<string, string> file = Assert.Single(files);
            Assert.Equal("base-text", file.Key);
            Assert.Equal("<<" + expected + ">>", file.Value.TrimEnd());
        }
    }

    [Fact]
    public void Compose_TeiRenderers_TemplatesFromOptions()
    {
        const string head = "<div n=\"{item-group}\">", tail = "</div>";
        TeiOffLinearTextTreeRenderer off = new();
        off.Configure(new XmlTextTreeRendererOptions
        {
            GroupHeadTemplate = head, GroupTailTemplate = tail
        });
        TeiAppLinearTextTreeRenderer linear = new();
        linear.Configure(new AppLinearTextTreeRendererOptions
        {
            GroupHeadTemplate = head, GroupTailTemplate = tail
        });
        TeiAppParallelTextTreeRenderer parallel = new();
        parallel.Configure(new TeiAppParallelTextTreeRendererOptions
        {
            GroupHeadTemplate = head, GroupTailTemplate = tail
        });

        foreach (ICadmusTextTreeRenderer renderer in
            new ICadmusTextTreeRenderer[] { off, linear, parallel })
        {
            string xml = Export(dir => GetTeiComposer(dir, renderer),
                "A:1 A:2 B:3")["base-text"];

            Assert.Matches("^<<<div n=\"A\"><p[^>]+>1</p><p[^>]+>2</p></div>" +
                "<div n=\"B\"><p[^>]+>3</p></div>>>\\s*$", xml);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compose_PlainText_TailInItsOwnFile(bool grouping)
    {
        Dictionary<string, string> files = Export(dir =>
        {
            FSPlainTextItemComposer composer = new()
            {
                TextTreeRenderer = new PlainRenderer()
            };
            composer.Configure(new FSPlainTextItemComposerOptions
            {
                OutputDirectory = dir, ItemGrouping = grouping
            });
            return composer;
        }, "A:1 A:2 B:3");

        if (grouping)
        {
            Assert.Equal(2, files.Count);
            Assert.Equal("[A:112A:2]", files["A"]);
            Assert.Equal("[B:33B:3]", files["B"]);
        }
        else
        {
            Assert.Equal("[A:112A:2][B:33B:3]", Assert.Single(files).Value);
        }
    }
}
