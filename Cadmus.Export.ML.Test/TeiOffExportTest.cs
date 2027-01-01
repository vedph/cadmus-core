using Cadmus.Core;
using Cadmus.Export.Config;
using Cadmus.Export.Filters;
using Cadmus.Export.ML.Renderers;
using Cadmus.General.Parts;
using Cadmus.Philology.Parts;
using Fusi.Tools.Data;
using Proteus.Rendering;
using Proteus.Rendering.Filters;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Xunit;

namespace Cadmus.Export.ML.Test;

/// <summary>
/// Tests for the links between text and layers in stand-off TEI.
/// </summary>
public sealed class TeiOffExportTest
{
    private const string LAYER = "it.vedph.token-text-layer:";
    private const string COMMENT = LAYER + "fr.it.vedph.comment";
    private const string APPARATUS = LAYER + "fr.it.vedph.apparatus";

    private static readonly XNamespace _tei = "http://www.tei-c.org/ns/1.0";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    #region Helpers
    private static Item GetItem(params string[] lines)
    {
        Item item = new()
        {
            Title = "test", Description = "test", FacetId = "text",
            CreatorId = "zeus", UserId = "zeus", SortKey = "test"
        };
        TokenTextPart part = new()
        {
            ItemId = item.Id, CreatorId = "zeus", UserId = "zeus",
            RoleId = PartBase.BASE_TEXT_ROLE_ID, Citation = "1"
        };
        for (int i = 0; i < lines.Length; i++)
            part.Lines.Add(new TextLine { Y = i + 1, Text = lines[i] });
        item.Parts.Add(part);
        return item;
    }

    private static Item GetCatullus() => GetItem(
        "Passer, deliciae meae puellae,",
        "quicum ludere, quem in sinu tenere,");

    private static void AddComments(Item item, params string[] locations)
    {
        TokenTextLayerPart<CommentLayerFragment> part = new()
        {
            ItemId = item.Id, CreatorId = "zeus", UserId = "zeus"
        };
        foreach (string location in locations)
        {
            part.Fragments.Add(new CommentLayerFragment
            {
                Location = location, Text = "about " + location
            });
        }
        item.Parts.Add(part);
    }

    private static TokenTextLayerPart<ApparatusLayerFragment> AddApparatus(
        Item item, string location, params ApparatusEntry[] entries)
    {
        TokenTextLayerPart<ApparatusLayerFragment>? part = item.Parts
            .OfType<TokenTextLayerPart<ApparatusLayerFragment>>()
            .FirstOrDefault();
        if (part == null)
        {
            part = new TokenTextLayerPart<ApparatusLayerFragment>
            {
                ItemId = item.Id, CreatorId = "zeus", UserId = "zeus"
            };
            item.Parts.Add(part);
        }
        part.Fragments.Add(new ApparatusLayerFragment
        {
            Location = location, Entries = [.. entries]
        });
        return part;
    }

    private static TreeNode<ExportedSegment> GetTree(Item item) =>
        new BlockLinearTextTreeFilter().Apply(
            new CadmusTextTreeBuilder(new TokenTextPartFlattener())
                .Build(item)!, item);

    private static string RenderApparatus(Item item,
        TeiOffApparatusJsonRendererOptions? options = null, string uri = "")
    {
        TeiOffApparatusJsonRenderer renderer = new();
        if (options != null) renderer.Configure(options);
        IPart part = item.Parts.First(
            p => p is TokenTextLayerPart<ApparatusLayerFragment>);

        return renderer.Render(
            JsonSerializer.Serialize(part, part.GetType(), _jsonOptions),
            new CadmusRendererContext { Source = item, TextUri = uri },
            GetTree(item));
    }

    private static XElement GetApp(Item item,
        TeiOffApparatusJsonRendererOptions? options = null) =>
        XElement.Parse(RenderApparatus(item, options)).Elements().Single();

    private static string GetNames(XElement element) =>
        string.Join(" ", element.Elements().Select(e => e.Name.LocalName));

    private static Dictionary<string, XDocument> Export(string options,
        params Item[] items)
    {
        string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            using Stream stream = typeof(TeiOffExportTest).Assembly
                .GetManifestResourceStream(
                "Cadmus.Export.ML.Test.Assets.TeiStandoff.json")!;
            JsonNode config = JsonNode.Parse(stream)!;
            JsonObject target =
                config["ItemComposers"]![0]!["Options"]!.AsObject();
            target["OutputDirectory"] = dir;
            foreach (KeyValuePair<string, JsonNode?> p in
                JsonNode.Parse(options)!.AsObject())
            {
                target[p.Key] = p.Value?.DeepClone();
            }

            IItemComposer composer = new StandardRenderingFactoryProvider()
                .GetFactory(config.ToJsonString(),
                    typeof(FSTeiOffItemComposer).Assembly)
                .GetComposer("default")!;
            composer.Open();
            foreach (Item item in items) composer.Compose(item);
            composer.Close();

            return Directory.GetFiles(dir).ToDictionary(
                f => Path.GetFileNameWithoutExtension(f),
                f => XDocument.Load(f, LoadOptions.PreserveWhitespace));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static Dictionary<string, string> GetSegments(XDocument doc) =>
        doc.Descendants(_tei + "seg").ToDictionary(
            e => e.Attribute(XNamespace.Xml + "id")!.Value, e => e.Value);
    #endregion

    #region Links
    [Fact]
    public void Links_OverlapAndLines_Ok()
    {
        Item item = GetCatullus();
        AddComments(item, "1.3-2.1", "1.4", "2.2@1x3");
        CadmusRendererContext context = new() { Source = item };
        TreeNode<ExportedSegment> tree = GetTree(item);

        FragmentLinkTable links = context.GetFragmentLinks(tree);

        Assert.Same(links, context.GetFragmentLinks(tree));
        Assert.Equal(["seg1", "seg2", "seg3"],
            links.GetSegmentIds(COMMENT + "@0"));
        Assert.Equal("meae puellae, quicum", links.GetText(COMMENT + "@0"));
        Assert.Equal(["seg2"], links.GetSegmentIds(COMMENT + "@1"));
        Assert.Equal("lud", links.GetText(COMMENT + "@2"));
        Assert.Empty(links.GetSegmentIds(COMMENT + "@3"));
        Assert.Equal("", links.GetText(COMMENT + "@3"));
    }

    [Fact]
    public void Links_NewTreeInSameContext_NewIds()
    {
        CadmusRendererContext context = new();
        string[] ids = [.. Enumerable.Range(0, 2).SelectMany(_ =>
        {
            Item item = GetCatullus();
            AddComments(item, "1.1");
            context.Source = item;
            return context.GetFragmentLinks(GetTree(item))
                .GetSegmentIds(COMMENT + "@0");
        })];
        Assert.Equal(["seg1", "seg2"], ids);
    }

    [Theory]
    [InlineData("x@1", "b", "b")]
    [InlineData("x@10", "a", "a")]
    [InlineData("x@", "a", "b")]
    public void FindFragmentBounds_ExactIndex(string prefix, string first,
        string last)
    {
        TreeNode<ExportedSegment> tree = CadmusTextTreeBuilder
            .BuildTreeFromRanges(
            [
                new AnnotatedTextRange(0, 0, "x@10") { Text = "a" },
                new AnnotatedTextRange(1, 1, "x@1") { Text = "b" }
            ], "ab");

        var bounds = MLJsonRenderer.FindFragmentBounds(prefix, tree);

        Assert.Equal(first, bounds!.Value.First.Data!.Text);
        Assert.Equal(last, bounds.Value.Last.Data!.Text);
    }
    #endregion

    #region Apparatus
    [Fact]
    public void Apparatus_Pointers_Ok()
    {
        Item item = GetCatullus();
        AddApparatus(item, "1.2", new ApparatusEntry { Value = "delicium" });
        AddApparatus(item, "1.4-2.1", new ApparatusEntry { IsAccepted = true });

        Assert.Equal($"<listApp source=\"^{item.Id}\" " +
            "xmlns=\"http://www.tei-c.org/ns/1.0\">" +
            "<app n=\"1\" from=\"t.xml#seg1\"><rdg n=\"1\">delicium</rdg>" +
            "</app><app n=\"2\" from=\"t.xml#seg2\" to=\"t.xml#seg3\">" +
            "<lem n=\"1\">puellae, quicum</lem></app></listApp>",
            RenderApparatus(item, null, "t.xml"));
    }

    [Fact]
    public void Apparatus_MoreThan10Fragments_OwnLemma()
    {
        Item item = GetItem("a b c d e f g h i j k l");
        // reversed, so that the text of @10 comes before that of @1
        for (int x = 12; x > 0; x--)
        {
            AddApparatus(item, "1." + x,
                new ApparatusEntry { IsAccepted = true });
        }
        Assert.Equal("lkjihgfedcba",
            XElement.Parse(RenderApparatus(item)).Value);
    }

    [Fact]
    public void Apparatus_LemFirstAndUnique()
    {
        Item item = GetCatullus();
        AddApparatus(item, "1.1",
            new ApparatusEntry { Value = "x" },
            new ApparatusEntry { IsAccepted = true },
            new ApparatusEntry { IsAccepted = true });

        XElement app = GetApp(item);

        Assert.Equal("lem rdg rdg", GetNames(app));
        Assert.Equal("2 1 3", string.Join(" ",
            app.Elements().Select(e => e.Attribute("n")!.Value)));
        Assert.Equal(["Passer,", "x", "Passer,"],
            app.Elements().Select(e => e.Value));
    }

    [Fact]
    public void Apparatus_Details_WitDetailOnlyForWitnesses()
    {
        Item item = GetCatullus();
        AddApparatus(item, "1.1", new ApparatusEntry
        {
            Value = "x",
            Witnesses = [new AnnotatedValue { Value = "O", Note = "wn" }],
            Authors = [new LocAnnotatedValue { Value = "Ellis", Note = "an" }]
        });

        XElement app = GetApp(item);

        Assert.Equal("rdg witDetail note", GetNames(app));
        string target = "#" + app.Element(_tei + "rdg")!
            .Attribute(XNamespace.Xml + "id")!.Value;
        Assert.All(app.Elements().Skip(1),
            e => Assert.Equal(target, e.Attribute("target")!.Value));
        Assert.Equal("#O", app.Element(_tei + "witDetail")!
            .Attribute("wit")!.Value);
        Assert.Equal("#Ellis", app.Element(_tei + "note")!
            .Attribute("resp")!.Value);
    }

    [Fact]
    public void Apparatus_NoteEntry_NoEmptyReading()
    {
        Item item = GetCatullus();
        AddApparatus(item, "1.1", new ApparatusEntry
        {
            Type = ApparatusEntryType.Note,
            Note = "hi",
            Authors = [new LocAnnotatedValue { Value = "Ellis" }]
        });

        XElement note = GetApp(item).Elements().Single();

        Assert.Equal("note", note.Name.LocalName);
        Assert.Equal("hi", note.Value);
        Assert.Equal("#Ellis", note.Attribute("resp")!.Value);
    }

    [Theory]
    [InlineData(ApparatusEntryType.AdditionBefore, "et", " ", "et deliciae")]
    [InlineData(ApparatusEntryType.AdditionAfter, "et", " ", "deliciae et")]
    [InlineData(ApparatusEntryType.AdditionBefore, "et ", " ", "et deliciae")]
    [InlineData(ApparatusEntryType.AdditionAfter, " et", " ", "deliciae et")]
    [InlineData(ApparatusEntryType.AdditionAfter, "que", "", "deliciaeque")]
    [InlineData(ApparatusEntryType.AdditionAfter, "que", null, "deliciaeque")]
    [InlineData(ApparatusEntryType.AdditionBefore, null, " ", "")]
    [InlineData(ApparatusEntryType.Replacement, "et", " ", "et")]
    public void Apparatus_Addition_FullReading(ApparatusEntryType type,
        string? value, string? separator, string expected)
    {
        Item item = GetCatullus();
        AddApparatus(item, "1.2",
            new ApparatusEntry { IsAccepted = true },
            new ApparatusEntry { Type = type, Value = value });
        TeiOffApparatusJsonRendererOptions options = new()
        {
            AdditionSeparator = separator
        };

        // stand-off
        XElement app = GetApp(item, options);
        Assert.Equal("deliciae", app.Element(_tei + "lem")!.Value);
        Assert.Equal(expected, app.Element(_tei + "rdg")!.Value);

        // embedded
        TeiAppLinearTextTreeRenderer renderer = new();
        renderer.Configure(options);
        XElement root = XElement.Parse("<r>" + renderer.Render(GetTree(item),
            new CadmusRendererContext { Source = item }) + "</r>");
        app = root.Descendants(_tei + "app").Single();
        Assert.Equal("deliciae", app.Element(_tei + "lem")!.Value);
        Assert.Equal(expected, app.Element(_tei + "rdg")!.Value);
    }

    [Theory]
    // replacement
    [InlineData("1", ApparatusEntryType.Replacement, "x", "x b c")]
    [InlineData("2", ApparatusEntryType.Replacement, "x", "a x c")]
    [InlineData("2-3", ApparatusEntryType.Replacement, "x", "a x")]
    [InlineData(" 1 - 2 ", ApparatusEntryType.Replacement, "x", "x c")]
    [InlineData("1-3", ApparatusEntryType.Replacement, "x", "x")]
    [InlineData("2", ApparatusEntryType.Replacement, " x ", "a x c")]
    // omission
    [InlineData("1", ApparatusEntryType.Replacement, null, "b c")]
    [InlineData("2", ApparatusEntryType.Replacement, "", "a c")]
    [InlineData("3", ApparatusEntryType.Replacement, null, "a b")]
    [InlineData("1-3", ApparatusEntryType.Replacement, null, "")]
    // addition
    [InlineData("1", ApparatusEntryType.AdditionBefore, "x", "x a b c")]
    [InlineData("2", ApparatusEntryType.AdditionBefore, "x", "a x b c")]
    [InlineData("2", ApparatusEntryType.AdditionAfter, "x", "a b x c")]
    // no subrange, or not usable
    [InlineData(null, ApparatusEntryType.Replacement, "x", "x")]
    [InlineData("0", ApparatusEntryType.Replacement, "x", "x")]
    [InlineData("4", ApparatusEntryType.Replacement, "x", "x")]
    [InlineData("2-4", ApparatusEntryType.Replacement, "x", "x")]
    [InlineData("3-2", ApparatusEntryType.Replacement, "x", "x")]
    [InlineData("1-2-3", ApparatusEntryType.Replacement, "x", "x")]
    [InlineData("first", ApparatusEntryType.Replacement, "x", "x")]
    public void Apparatus_Subrange_FullReading(string? subrange,
        ApparatusEntryType type, string? value, string expected)
    {
        // the same text, in a single line or in two
        foreach (string text in new[] { "a b c d", "a b|c d" })
        {
            Item item = GetItem(text.Split('|'));
            AddApparatus(item, text.Contains('|') ? "1.1-2.1" : "1.1-1.3",
                new ApparatusEntry
                {
                    Type = type, Subrange = subrange, Value = value,
                    Witnesses = [new AnnotatedValue { Value = "O" }]
                });
            TeiOffApparatusJsonRendererOptions options = new()
            {
                ZeroVariantType = "omissio"
            };
            TeiAppLinearTextTreeRenderer embedded = new();
            embedded.Configure(options);

            foreach (XElement app in new[]
            {
                GetApp(item, options),
                GetEmbeddedApp(embedded.Render(GetTree(item),
                    new CadmusRendererContext { Source = item })!),
                GetEmbeddedApp(RenderParallel(item, new()
                {
                    ZeroVariantType = "omissio"
                }))
            })
            {
                XElement rdg = app.Element(_tei + "rdg")
                    ?? app.Element("rdg")!;
                Assert.Equal(expected, rdg.Value);
                // only an empty reading is an omission
                Assert.Equal(expected.Length == 0 ? "omissio" : null,
                    rdg.Attribute("type")?.Value);
            }
        }
    }

    private static XElement GetEmbeddedApp(string xml) =>
        XElement.Parse("<r>" + xml + "</r>").Descendants()
            .Single(e => e.Name.LocalName == "app");

    [Fact]
    public void Apparatus_SubrangeSampleFromModel_FullReadings()
    {
        Item item = GetItem("de nominibus dubiis");
        AddApparatus(item, "1.1-1.3",
            new ApparatusEntry
            {
                Type = ApparatusEntryType.AdditionBefore,
                Subrange = "1", Value = "incipit"
            },
            new ApparatusEntry { Value = "de dubiis nominibus" });

        Assert.Equal("<p n=\"1\"><app n=\"1\">" +
            "<lem>de nominibus dubiis</lem>" +
            "<rdg n=\"1\">incipit de nominibus dubiis</rdg>" +
            "<rdg n=\"2\">de dubiis nominibus</rdg></app></p>",
            RenderEmbedded(item));
    }

    [Theory]
    [InlineData(null, null, "omissio", "omissio", null)]
    [InlineData(null, "margin", "omissio", "omissio", "margin")]
    [InlineData(null, "margin", null, "margin", null)]
    [InlineData(null, "margin", "", "margin", null)]
    [InlineData(null, null, "", null, null)]
    [InlineData("x", "margin", "omissio", "margin", null)]
    public void Apparatus_TagAndOmission_TypeAndSubtype(string? value,
        string? tag, string? zeroType, string? type, string? subtype)
    {
        Item item = GetItem("a b c");
        AddApparatus(item, "1.2", new ApparatusEntry
        {
            Value = value, Tag = tag
        });
        TeiOffApparatusJsonRendererOptions options = new()
        {
            ZeroVariantType = zeroType
        };
        TeiAppLinearTextTreeRenderer embedded = new();
        embedded.Configure(options);

        foreach (XElement app in new[]
        {
            GetApp(item, options),
            GetEmbeddedApp(embedded.Render(GetTree(item),
                new CadmusRendererContext { Source = item })!),
            GetEmbeddedApp(RenderParallel(item, new()
            {
                ZeroVariantType = zeroType
            }))
        })
        {
            XElement rdg = app.Elements()
                .Single(e => e.Name.LocalName == "rdg");
            Assert.Equal(type, rdg.Attribute("type")?.Value);
            Assert.Equal(subtype, rdg.Attribute("subtype")?.Value);
        }
    }

    [Fact]
    public void Apparatus_WitnessWithMoreSubranges_Combined()
    {
        Item item = GetItem("de nominibus dubiis");
        AddApparatus(item, "1.1-1.3",
            new ApparatusEntry
            {
                Subrange = "1", Value = "a", Note = "n1",
                Witnesses =
                [
                    new AnnotatedValue { Value = "A", Note = "mg" },
                    new AnnotatedValue { Value = "B" }
                ]
            },
            new ApparatusEntry
            {
                Subrange = "3", Value = "dubii", Note = "n2",
                Witnesses =
                [
                    new AnnotatedValue { Value = "A", Note = "mg" },
                    new AnnotatedValue { Value = "C" }
                ]
            });
        const string rdgs = "<rdg n=\"1\" wit=\"#B\">a nominibus dubiis" +
            "<note>n1</note></rdg>" +
            "<rdg n=\"1 2\" xml:id=\"rdg1\" wit=\"#A\">a nominibus dubii" +
            "<note>n1</note><note>n2</note></rdg>" +
            "<witDetail target=\"#rdg1\" wit=\"#A\">mg</witDetail>" +
            "<rdg n=\"2\" wit=\"#C\">de nominibus dubii<note>n2</note></rdg>" +
            "</app>";

        string expected = "<p n=\"1\"><app n=\"1\">" +
            "<lem>de nominibus dubiis</lem>" + rdgs + "</p>";
        Assert.Equal(expected, RenderEmbedded(item));
        Assert.Equal(expected, RenderParallel(item, new()
        {
            NoItemSource = true
        }).Replace(" xmlns=\"http://www.tei-c.org/ns/1.0\"", ""));
        Assert.EndsWith(rdgs, GetApp(item).ToString(
            SaveOptions.DisableFormatting)
            .Replace(" xmlns=\"http://www.tei-c.org/ns/1.0\"", ""));
    }

    [Fact]
    public void Apparatus_Addition_DefaultIsSpace()
    {
        Item item = GetCatullus();
        AddApparatus(item, "1.2", new ApparatusEntry
        {
            Type = ApparatusEntryType.AdditionBefore, Value = "et"
        });

        Assert.Equal("et deliciae", GetApp(item).Value);
        Assert.Contains("<rdg n=\"1\">et deliciae</rdg>",
            new TeiAppLinearTextTreeRenderer().Render(GetTree(item),
                new CadmusRendererContext { Source = item }));
    }

    private static string RenderEmbedded(Item item)
    {
        TeiAppLinearTextTreeRenderer renderer = new();
        renderer.Configure(new AppLinearTextTreeRendererOptions
        {
            NoItemSource = true
        });
        return renderer.Render(GetTree(item),
            new CadmusRendererContext { Source = item })!
            .Replace(" xmlns=\"http://www.tei-c.org/ns/1.0\"", "");
    }

    [Fact]
    public void Embedded_NothingAccepted_BaseTextKept()
    {
        Item item = GetItem("a b c");
        AddApparatus(item, "1.2", new ApparatusEntry { Value = "x" });
        Assert.Equal("<p n=\"1\">a <app n=\"1\"><lem>b</lem>" +
            "<rdg n=\"1\">x</rdg></app> c</p>", RenderEmbedded(item));
    }

    [Theory]
    // middle of a line to middle of the next
    [InlineData("1.2-2.1", "<p n=\"1\">a @b<lb n=\"2\" />c#</p>" +
        "<p n=\"2\"> d</p><p n=\"3\">e</p>", "b c")]
    // up to the end of a line
    [InlineData("1.2-2.2", "<p n=\"1\">a @b<lb n=\"2\" />c d#</p>" +
        "<p n=\"3\">e</p>", "b c d")]
    // up to the end of the text
    [InlineData("1.2-3.1", "<p n=\"1\">a @b<lb n=\"2\" />c d" +
        "<lb n=\"3\" />e#</p>", "b c d e")]
    // single line
    [InlineData("1.2", "<p n=\"1\">a @b#</p><p n=\"2\">c d</p>" +
        "<p n=\"3\">e</p>", "b")]
    public void Embedded_MoreLines_SingleApp(string location, string expected,
        string text)
    {
        foreach (bool accepted in new[] { false, true })
        {
            Item item = GetItem("a b", "c d", "e");
            ApparatusEntry addition = new()
            {
                Type = ApparatusEntryType.AdditionAfter, Value = "x"
            };
            if (accepted)
            {
                AddApparatus(item, location,
                    new ApparatusEntry { IsAccepted = true }, addition);
            }
            else
            {
                AddApparatus(item, location, addition);
            }

            string lem = accepted ? "<lem n=\"1\">" : "<lem>";
            string n = accepted ? "2" : "1";
            Assert.Equal(expected
                .Replace("@", "<app n=\"1\">" + lem)
                .Replace("#", $"</lem><rdg n=\"{n}\">{text} x</rdg></app>"),
                RenderEmbedded(item));
        }
    }

    [Theory]
    // the entry equal to the text is lem, with its own data
    [InlineData("1.2", false, "x|b", "<lem n=\"2\" wit=\"#W2\">b</lem>" +
        "<rdg n=\"1\" wit=\"#W1\">x</rdg>")]
    // only the first one
    [InlineData("1.2", false, "b|b", "<lem n=\"1\" wit=\"#W1\">b</lem>" +
        "<rdg n=\"2\" wit=\"#W2\">b</rdg>")]
    // the accepted entry wins (here the last one)
    [InlineData("1.2", true, "b|", "<lem n=\"2\" wit=\"#W2\">b</lem>" +
        "<rdg n=\"1\" wit=\"#W1\">b</rdg>")]
    // more lines
    [InlineData("1.3-2.1", false, "x|c d",
        "<lem n=\"2\" wit=\"#W2\">c<lb n=\"2\" />d</lem>" +
        "<rdg n=\"1\" wit=\"#W1\">x</rdg>")]
    // no match: case is relevant
    [InlineData("1.2", false, "B", null)]
    public void Apparatus_EntryEqualToText_IsLem(string location,
        bool accepted, string values, string? expected)
    {
        Item item = GetItem("a b c", "d e");
        ApparatusEntry[] entries = [.. values.Split('|').Select((v, i) =>
            new ApparatusEntry
            {
                Value = v,
                Witnesses = [new AnnotatedValue { Value = $"W{i + 1}" }]
            })];
        entries[^1].IsAccepted = accepted;
        AddApparatus(item, location, entries);

        string embedded = RenderEmbedded(item);
        string standoff = RenderApparatus(item);

        if (expected == null)
        {
            Assert.Contains("<lem>b</lem><rdg", embedded);
            Assert.DoesNotContain("<lem", standoff);
        }
        else
        {
            Assert.Contains(">" + expected + "</app>", embedded);
            Assert.Contains(">" + expected.Replace("<lb n=\"2\" />", " ") +
                "</app>", standoff);
        }
    }

    [Fact]
    public void Embedded_ValidContent_LikeStandoff()
    {
        Item item = GetItem("a b c");
        AddApparatus(item, "1.2",
            new ApparatusEntry
            {
                Value = "x",
                Authors = [new LocAnnotatedValue { Value = "E", Note = "an" }]
            },
            new ApparatusEntry { IsAccepted = true },
            new ApparatusEntry { IsAccepted = true },
            new ApparatusEntry { Type = ApparatusEntryType.Note, Note = "hi" });

        Assert.Equal("<p n=\"1\">a <app n=\"1\"><lem n=\"2\">b</lem>" +
            "<rdg n=\"1\" xml:id=\"rdg1\" resp=\"#E\">x</rdg>" +
            "<note target=\"#rdg1\" resp=\"#E\">an</note>" +
            "<rdg n=\"3\">b</rdg><note n=\"4\">hi</note></app> c</p>",
            RenderEmbedded(item));
    }

    [Fact]
    public void Embedded_OtherLayerInsideEntry_SingleApp()
    {
        // the comment splits the text of the entry into more nodes
        Item item = GetItem("a b c d");
        AddApparatus(item, "1.2-1.3", new ApparatusEntry { Value = "x" });
        AddComments(item, "1.3");
        Assert.Equal("<p n=\"1\">a <app n=\"1\"><lem>b c</lem>" +
            "<rdg n=\"1\">x</rdg></app> d</p>", RenderEmbedded(item));
    }

    [Theory]
    [InlineData(ApparatusEntryType.AdditionBefore, false, null, "et b")]
    [InlineData(ApparatusEntryType.AdditionAfter, false, null, "b et")]
    [InlineData(ApparatusEntryType.AdditionAfter, false, "", "bet")]
    [InlineData(ApparatusEntryType.AdditionBefore, true, null, null)]
    [InlineData(ApparatusEntryType.Replacement, false, null, "et")]
    public void Parallel_Addition_FullReading(ApparatusEntryType type,
        bool accepted, string? separator, string? expected)
    {
        Item item = GetItem("a b c");
        AddApparatus(item, "1.2", new ApparatusEntry
        {
            Type = type, IsAccepted = accepted, Value = "et",
            Witnesses = [new AnnotatedValue { Value = "O" }]
        });
        AppParallelTextTreeFilter filter = new();
        if (separator != null)
        {
            filter.Configure(new AppParallelTextTreeFilterOptions
            {
                AdditionSeparator = separator
            });
        }

        TreeNode<ExportedSegment> tree = filter.Apply(GetTree(item), item);

        List<string> texts = [];
        tree.Traverse(node =>
        {
            if (node.Data?.Text != null &&
                node.Data.Features?.Any(f => f.Value == "w:O") == true)
            {
                texts.Add(node.Data.Text);
            }
            return true;
        });
        Assert.Equal($"a {expected ?? "b"} c", string.Concat(texts));

        // the TEI renderer gives the same reading from the merged tree
        string xml = RenderParallel(item, new()
        {
            AdditionSeparator = separator ?? " "
        }, tree: tree);
        Assert.Contains(expected == null
            ? "<lem n=\"1\" wit=\"#O\">b</lem></app>"
            : $"<lem>b</lem><rdg n=\"1\" wit=\"#O\">{expected}</rdg></app>",
            xml);
    }

    [Fact]
    public void EmbeddedAndParallel_BlankLines_Numbered()
    {
        Item item = GetItem("", "a b", "", "c d", "", "e");
        AddApparatus(item, "2.2-4.1", GetEntry("x", "O"));
        const string xml = "<p n=\"1\" /><p n=\"2\">a <app n=\"1\">" +
            "<lem>b<lb n=\"3\" /><lb n=\"4\" />c</lem>" +
            "<rdg n=\"1\" wit=\"#O\">x</rdg></app></p>" +
            "<p n=\"4\"> d</p><p n=\"5\" /><p n=\"6\">e</p>";

        Assert.Equal(xml, RenderEmbedded(item));
        Assert.Equal(xml, RenderParallel(item));
        Assert.Equal(xml, RenderParallel(item, tree:
            new AppParallelTextTreeFilter().Apply(GetTree(item), item)));
    }

    [Fact]
    public void Embedded_BlankLineAfterEntryWithMoreLines_Kept()
    {
        Item item = GetItem("a", "b", "");
        AddApparatus(item, "1.1-2.1", new ApparatusEntry { Value = "x" });

        Assert.Equal("<p n=\"1\"><app n=\"1\"><lem>a<lb n=\"2\" />b</lem>" +
            "<rdg n=\"1\">x</rdg></app></p><p n=\"3\" />",
            RenderEmbedded(item));
    }

    [Fact]
    public void EmbeddedAndParallel_EmptyText_EmptyBlock()
    {
        Item item = GetItem("");
        Assert.Equal("<p n=\"1\" />", RenderEmbedded(item));
        Assert.Equal("<p n=\"1\" />", RenderParallel(item));
    }

    private static string RenderParallel(Item item,
        TeiAppParallelTextTreeRendererOptions? options = null,
        string? contextWitnesses = null,
        TreeNode<ExportedSegment>? tree = null)
    {
        options ??= new();
        options.NoItemSource = true;
        TeiAppParallelTextTreeRenderer renderer = new();
        renderer.Configure(options);

        CadmusRendererContext context = new() { Source = item };
        if (contextWitnesses != null)
        {
            context.Data[TeiAppParallelTextTreeRenderer.CONTEXT_WITNESSES_KEY] =
                contextWitnesses;
        }
        return renderer.Render(tree ?? GetTree(item), context)!
            .Replace(" xmlns=\"http://www.tei-c.org/ns/1.0\"", "");
    }

    private static ApparatusEntry GetEntry(string? value, string wit,
        string author = "") => new()
        {
            Type = value == null
                ? ApparatusEntryType.Note : ApparatusEntryType.Replacement,
            Value = value,
            Note = value == null ? "hi" : null,
            Witnesses = [.. wit.Split(' ',
                StringSplitOptions.RemoveEmptyEntries)
                .Select(w => new AnnotatedValue { Value = w })],
            Authors = [.. author.Split(' ',
                StringSplitOptions.RemoveEmptyEntries)
                .Select(a => new LocAnnotatedValue { Value = a })]
        };

    /// <summary>
    /// Gets an item whose apparatus has only discarded variants and notes:
    /// O and G have a variant for a, R for c; E has a conjecture for c;
    /// and there is a note about G in c.
    /// </summary>
    private static Item GetNegativeApparatus()
    {
        Item item = GetItem("a b c");
        AddApparatus(item, "1.1", GetEntry("x", "O G"));
        AddApparatus(item, "1.3", GetEntry("y", "R"), GetEntry("z", "", "E"),
            GetEntry(null, "G"));
        return item;
    }

    public static TheoryData<TeiAppParallelTextTreeRendererOptions?, string?,
        string, string> GetWitnessesData() => new()
    {
        // collected from the item; the author is only in his conjecture,
        // and a witness having just a note agrees with the text
        { null, null, "<lem wit=\"#R\">", "<lem wit=\"#O #G\">" },
        // from options
        { new() { Witnesses = ["A", "G", "O"] }, null,
            "<lem wit=\"#A\">", "<lem wit=\"#A #G #O\">" },
        // from context, winning over options
        { new() { Witnesses = ["A"] }, " R  Z ",
            "<lem wit=\"#R #Z\">", "<lem wit=\"#Z\">" },
        { null, "", "<lem>", "<lem>" },
        // replaced or ignored
        { new() { WitReplacements = new Dictionary<string, string>
            { ["G"] = "O", ["R"] = "" } }, null,
            "<lem>", "<lem wit=\"#O\">" },
        // explicit only
        { new() { NoImplicitWitnesses = true, Witnesses = ["A"] }, "Z",
            "<lem>", "<lem>" }
    };

    [Theory]
    [MemberData(nameof(GetWitnessesData))]
    public void Parallel_ImplicitWitnesses_Ok(
        TeiAppParallelTextTreeRendererOptions? options,
        string? contextWitnesses, string lemA, string lemC)
    {
        string xml = RenderParallel(GetNegativeApparatus(), options,
            contextWitnesses);

        Assert.Contains(lemA + "a</lem>", xml);
        Assert.Contains(lemC + "c</lem>", xml);
    }

    [Fact]
    public void Parallel_Replacements_AppliedToReadings()
    {
        string xml = RenderParallel(GetNegativeApparatus(), new()
        {
            WitReplacements = new Dictionary<string, string>
            {
                ["G"] = "O", ["R"] = ""
            },
            AuthReplacements = new Dictionary<string, string>
            {
                ["E"] = "Ellis"
            }
        });
        Assert.Equal("<p n=\"1\"><app n=\"1\"><lem>a</lem>" +
            "<rdg n=\"1\" wit=\"#O\">x</rdg></app> b <app n=\"2\">" +
            "<lem wit=\"#O\">c</lem><rdg n=\"1\">y</rdg>" +
            "<rdg n=\"2\" resp=\"#Ellis\">z</rdg>" +
            "<witDetail n=\"3\" wit=\"#O\">hi</witDetail></app></p>", xml);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Parallel_MergedTree_SameAsLinear(bool binary)
    {
        Item item = GetItem("a b", "c d");
        AddApparatus(item, "1.1", GetEntry("x", "O"));
        AddApparatus(item, "1.2-2.1", GetEntry("y", "R"));
        AppParallelTextTreeFilter filter = new();
        filter.Configure(new() { IsBinary = binary });

        string xml = RenderParallel(item);

        Assert.Equal("<p n=\"1\"><app n=\"1\"><lem wit=\"#R\">a</lem>" +
            "<rdg n=\"1\" wit=\"#O\">x</rdg></app> <app n=\"2\">" +
            "<lem wit=\"#O\">b<lb n=\"2\" />c</lem>" +
            "<rdg n=\"1\" wit=\"#R\">y</rdg></app></p>" +
            "<p n=\"2\"> d</p>", xml);
        Assert.Equal(xml, RenderParallel(item,
            tree: filter.Apply(GetTree(item), item)));
    }

    [Fact]
    public void Apparatus_NoteWithValue_IsNotReading()
    {
        Item item = GetItem("a b c");
        AddApparatus(item, "1.2",
            new ApparatusEntry
            {
                Type = ApparatusEntryType.Note, Value = "b", Note = "hi"
            },
            new ApparatusEntry { Type = ApparatusEntryType.Note, Value = "v" });

        Assert.Contains("><note n=\"1\">hi</note><note n=\"2\">v</note></app>",
            RenderApparatus(item));
        Assert.Contains("<lem>b</lem><note n=\"1\">hi</note>" +
            "<note n=\"2\">v</note></app>", RenderEmbedded(item));
    }

    [Fact]
    public void Apparatus_Options_Applied()
    {
        Item item = GetCatullus();
        AddApparatus(item, "1.1",
            new ApparatusEntry { IsAccepted = true },
            new ApparatusEntry());
        TeiOffApparatusJsonRendererOptions options = new()
        {
            NoItemSource = true, NoNAttribute = true, ZeroVariantType = "om"
        };

        XElement list = XElement.Parse(RenderApparatus(item, options));

        Assert.Null(list.Attribute("source"));
        XElement app = list.Elements().Single();
        Assert.Empty(app.DescendantsAndSelf().Attributes("n"));
        Assert.Null(app.Element(_tei + "lem")!.Attribute("type"));
        Assert.Equal("om", app.Element(_tei + "rdg")!.Attribute("type")!.Value);
    }

    [Fact]
    public void Apparatus_NoFragments_Empty()
    {
        Item item = GetCatullus();
        AddApparatus(item, "1.1").Fragments.Clear();
        Assert.Equal("", RenderApparatus(item));
    }
    #endregion

    #region Composer
    [Fact]
    public void Compose_Layers_SeparateLinkedFiles()
    {
        Item[] items = [GetCatullus(), GetCatullus()];
        foreach (Item item in items)
        {
            AddComments(item, "1.2-2.1", "2.2");
            AddApparatus(item, "1.2",
                new ApparatusEntry { IsAccepted = true },
                new ApparatusEntry { Value = "delicium" });
        }

        Dictionary<string, XDocument> docs = Export("{}", items);

        Assert.Equal(
            ["base-text", "fr.it.vedph.apparatus", "fr.it.vedph.comment"],
            docs.Keys.Order());
        Assert.All(docs.Values, d => Assert.Equal(
            _tei + "teiHeader", d.Root!.Elements().First().Name));

        Dictionary<string, string> segments = GetSegments(docs["base-text"]);
        string[] texts = [.. docs["fr.it.vedph.comment"]
            .Descendants(_tei + "note").Select(n => string.Concat(
                n.Attribute("target")!.Value.Split(' ').Select(t =>
                {
                    Assert.StartsWith("base-text.xml#", t);
                    return segments[t[14..]];
                })))];
        Assert.Equal(["deliciae meae puellae,quicum", "ludere,",
            "deliciae meae puellae,quicum", "ludere,"], texts);

        XElement[] apps = [.. docs["fr.it.vedph.apparatus"]
            .Descendants(_tei + "app")];
        Assert.Equal(2, apps.Length);
        Assert.All(apps, a => Assert.Equal("deliciae",
            segments[a.Attribute("from")!.Value[14..]]));
    }

    [Fact]
    public void Compose_LayerWithoutRenderer_Ignored()
    {
        Item item = GetCatullus();
        AddComments(item, "1.1");
        AddApparatus(item, "1.2", new ApparatusEntry { Value = "delicium" });

        Dictionary<string, XDocument> docs = Export(
            $$"""{ "JsonRendererKeys": [ "{{APPARATUS}}" ] }""", item);

        Assert.Equal(["base-text", "fr.it.vedph.apparatus"],
            docs.Keys.Order());
        Assert.Equal(["deliciae"], GetSegments(docs["base-text"]).Values);
    }

    [Fact]
    public void Compose_NoRenderers_PlainText()
    {
        Item item = GetCatullus();
        AddComments(item, "1.1");

        Dictionary<string, XDocument> docs = Export(
            """{ "JsonRendererKeys": [] }""", item);

        Assert.Empty(GetSegments(docs.Single().Value));
    }

    [Fact]
    public void Compose_TextUri_Used()
    {
        Item item = GetCatullus();
        AddComments(item, "1.1");

        Dictionary<string, XDocument> docs = Export(
            """{ "TextUri": "http://x.org/t" }""", item);

        Assert.Equal("http://x.org/t#seg1", docs["fr.it.vedph.comment"]
            .Descendants(_tei + "note").Single().Attribute("target")!.Value);
    }

    [Theory]
    // no selection
    [InlineData("{}", "base-text fr.it.vedph.apparatus fr.it.vedph.comment", 2)]
    // by role
    [InlineData("""{ "LayerKeys": [ "fr.it.vedph.comment" ] }""",
        "base-text fr.it.vedph.comment", 1)]
    // by type and role
    [InlineData("""
        { "LayerKeys": [
          "it.vedph.token-text-layer:fr.it.vedph.apparatus" ] }
        """, "base-text fr.it.vedph.apparatus", 1)]
    // another type, or another role of the same fragment
    [InlineData("""
        { "LayerKeys": [ "other:fr.it.vedph.apparatus",
          "fr.it.vedph.comment:x" ] }
        """, "base-text", 0)]
    [InlineData("""{ "LayerKeys": [] }""", "base-text", 0)]
    // a selected layer still requires its renderer
    [InlineData("""
        { "LayerKeys": [ "fr.it.vedph.comment" ], "JsonRendererKeys": [] }
        """, "base-text", 0)]
    public void Compose_LayerKeys_Selected(string options, string files,
        int segments)
    {
        Item item = GetCatullus();
        AddComments(item, "1.1");
        AddApparatus(item, "1.3", new ApparatusEntry { Value = "x" });

        Dictionary<string, XDocument> docs = Export(options, item);

        Assert.Equal(files, string.Join(" ", docs.Keys.Order()));
        Assert.Equal(segments, GetSegments(docs["base-text"]).Count);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData("fr.it.vedph.apparatus", 1)]
    [InlineData("fr.it.vedph.comment", 0)]
    public void Compose_LayerKeysWithEmbeddedApparatus_Selected(
        string? key, int count)
    {
        Item item = GetCatullus();
        AddComments(item, "1.1");
        AddApparatus(item, "1.3", new ApparatusEntry { Value = "x" });
        foreach (ICadmusTextTreeRenderer renderer in
            new ICadmusTextTreeRenderer[]
            {
                new TeiAppLinearTextTreeRenderer(),
                new TeiAppParallelTextTreeRenderer()
            })
        {
            using StringWriter writer = new();
            ItemComposition output = new();
            output.Writers[PartBase.BASE_TEXT_ROLE_ID] = writer;
            FSTeiItemComposer composer = new()
            {
                TextPartFlattener = new TokenTextPartFlattener(),
                TextTreeFilters = [new BlockLinearTextTreeFilter()],
                TextTreeRenderer = renderer,
                LayerKeys = key != null ? new HashSet<string> { key } : null
            };

            composer.Open(output);
            composer.Compose(item);

            XElement root = XElement.Parse($"<r>{writer}</r>",
                LoadOptions.PreserveWhitespace);
            Assert.Equal(count, root.Descendants(_tei + "app").Count());
            Assert.StartsWith("Passer, deliciae meae", root.Value);
        }
    }

    [Fact]
    public void Compose_BlankLines_Numbered()
    {
        Item item = GetItem("", "a", "", "", "b", "");
        AddComments(item, "2.1-5.1");

        Dictionary<string, XDocument> docs = Export("{}", item);

        XElement[] blocks = [.. docs["base-text"].Descendants(_tei + "body")
            .Descendants(_tei + "p")];
        Assert.Equal("1: 2:a 3: 4: 5:b 6:", string.Join(" ", blocks.Select(
            p => p.Attribute("n")!.Value + ":" + p.Value)));
        // blank lines are not linked
        Assert.Equal(["a", "b"], GetSegments(docs["base-text"]).Values);
        Assert.Equal("base-text.xml#seg1 base-text.xml#seg2",
            docs["fr.it.vedph.comment"].Descendants(_tei + "note").Single()
                .Attribute("target")!.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compose_EmptyText_OtherItemsExported(bool hasLine)
    {
        Item empty = hasLine ? GetItem("") : GetItem();
        AddComments(empty);

        Dictionary<string, XDocument> docs = Export("{}",
            GetItem("a"), empty, GetItem("b"));

        Assert.Equal("a||b", string.Join("|", docs["base-text"]
            .Descendants(_tei + "body").Descendants(_tei + "p")
            .Select(p => p.Value)));
    }
    #endregion

    [Theory]
    [InlineData("""{"typeId":"t","roleId":"r","fragments":[{},{}]}""",
        """{"typeId":"t","roleId":"r","fragments":[{"_key":"t:r@0"},{"_key":"t:r@1"}]}""")]
    [InlineData("""{"root":{"typeId":"t","fragments":[{}]}}""",
        """{"root":{"typeId":"t","fragments":[{"_key":"t@0"}]}}""")]
    [InlineData("""{"a":1}""", """{"a":1}""")]
    [InlineData("""[1]""", """[1]""")]
    public void DecorateLayerPartFrr_RootOrNot_Ok(string json, string expected)
    {
        Assert.Equal(expected, JsonDecorator.DecorateLayerPartFrr(json));
    }
}
