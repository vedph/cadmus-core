using Cadmus.Core;
using Cadmus.Export.Config;
using Cadmus.Export.Renderers;
using Cadmus.General.Parts;
using Fusi.Tools.Data;
using Proteus.Rendering;
using Proteus.Rendering.Filters;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace Cadmus.Export.Test;

/// <summary>
/// Tests for plain text export, i.e. composer and renderer.
/// </summary>
public sealed class FSPlainTextItemComposerTest
{
    private static Item GetItem(string? group, string title,
        params string[] lines)
    {
        Item item = new() { Title = title, GroupId = group };
        if (lines.Length > 0)
        {
            TokenTextPart part = new() { RoleId = PartBase.BASE_TEXT_ROLE_ID };
            for (int i = 0; i < lines.Length; i++)
                part.Lines.Add(new TextLine { Y = i + 1, Text = lines[i] });
            item.Parts.Add(part);
        }
        return item;
    }

    private static string Export(string options, params Item[] items) =>
        Export(options, 1, items);

    /// <summary>
    /// Exports items using a configuration having only builtin components,
    /// and returns name and content of each file.
    /// </summary>
    private static string Export(string options, int times, Item[] items)
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "cadmus-txt-" + Guid.NewGuid().ToString("N"));
        string config = """
            {
              "TextPartFlatteners": [
                { "Keys": "token", "Id": "it.vedph.text-flattener.token" }
              ],
              "TextTreeFilters": [
                { "Keys": "block",
                  "Id": "it.vedph.text-tree-filter.block-linear" }
              ],
              "TextTreeRenderers": [
                { "Keys": "txt",
                  "Id": "it.vedph.text-tree-renderer.txt-linear",
                  "Options": { "LineEnd": "/", "ItemEnd": "." } }
              ],
              "ItemComposers": [
                { "Keys": "default", "Id": "it.vedph.item-composer.txt.fs",
                  "Options": {
                    "TextPartFlattenerKey": "token",
                    "TextTreeFilterKeys": [ "block" ],
                    "TextTreeRendererKey": "txt",
                    "OutputDirectory": DIR
                    OPTIONS
                  } }
              ]
            }
            """.Replace("DIR", JsonSerializer.Serialize(dir))
               .Replace("OPTIONS", options);
        try
        {
            IItemComposer composer = new StandardRenderingFactoryProvider()
                .GetFactory(config).GetComposer("default")!;
            for (int i = 0; i < times; i++)
            {
                composer.Open();
                foreach (Item item in items) composer.Compose(item);
                composer.Close();
            }
            return string.Join(" ", Directory.GetFiles(dir, "*",
                SearchOption.AllDirectories).Select(f =>
                    $"{Path.GetRelativePath(dir, f)}={File.ReadAllText(f)}")
                .Order(StringComparer.Ordinal));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private const string GROUPING = """
        , "ItemGrouping": true, "TextHead": "<{item-title}|",
        "TextTail": "|{item-title}>"
        """;

    [Fact]
    public void Compose_NoGrouping_SingleFile()
    {
        Assert.Equal("t1.txt=a//b.c.", Export("",
            GetItem("A", "t1", "a", "", "b"), GetItem("B", "t2", "c")));
    }

    [Fact]
    public void Compose_Grouping_HeadAndTailInEachFile()
    {
        // tails refer to the last item of their own group. The composer
        // can be used more than once
        foreach (int times in new[] { 1, 2 })
        {
            Assert.Equal("A.txt=<t1|a.b.|t2> B.txt=<t3|c.|t3>",
                Export(GROUPING, times,
                [
                    GetItem("A", "t1", "a"), GetItem("A", "t2", "b"),
                    GetItem("B", "t3", "c")
                ]));
        }
    }

    [Fact]
    public void Compose_GroupNames_ValidAndUnique()
    {
        // / is not allowed everywhere, unlike e.g. :
        Assert.Equal("a_b.txt=<t1|a.|t1> a_b_2.txt=<t2|b.|t2> " +
            "a_b_3.txt=<t3|c.|t3>", Export(GROUPING,
            GetItem("a/b", "t1", "a"), GetItem("a_b", "t2", "b"),
            // same group again: do not overwrite its file
            GetItem("a/b", "t3", "c")));
    }

    [Fact]
    public void Compose_ItemsWithoutGroupOrText_Ok()
    {
        Assert.Equal("A.txt=<t2|b.|t2> t1.txt=<t1|a.|t1> t4.txt=<t4|d.|t4>",
            Export(GROUPING,
            GetItem(null, "t1", "a"), GetItem("A", "t2", "b"),
            // no text, no file
            GetItem("B", "t3"), GetItem(null, "t4", "d")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_LinesSplitOrNot_SameText(bool split)
    {
        Item item = GetItem(null, "t", "", "a b", "", "c", "");
        item.Parts.Add(new TokenTextLayerPart<CommentLayerFragment>
        {
            Fragments =
            [
                new CommentLayerFragment { Location = "2.1" },
                new CommentLayerFragment { Location = "2.2" },
                new CommentLayerFragment { Location = "4.1" }
            ]
        });
        TreeNode<ExportedSegment> tree = new CadmusTextTreeBuilder(
            new TokenTextPartFlattener()).Build(item)!;
        if (split) tree = new BlockLinearTextTreeFilter().Apply(tree);

        string nl = Environment.NewLine;
        Assert.Equal($"{nl}a b{nl}{nl}c{nl}{nl}",
            new TxtLinearTextTreeRenderer().Render(tree,
                new CadmusRendererContext { Source = item }));
    }

    [Fact]
    public void Render_EmptyText_OnlyItemEnd()
    {
        Assert.Equal(Environment.NewLine, new TxtLinearTextTreeRenderer()
            .Render(new TreeNode<ExportedSegment>(),
                new CadmusRendererContext()));
    }
}
