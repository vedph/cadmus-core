using Cadmus.Core;
using Cadmus.Core.Layers;
using Cadmus.Export.Config;
using Cadmus.General.Parts;
using Cadmus.Philology.Parts;
using Cadmus.Refs.Bricks;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Cadmus.Export.Test;

/// <summary>
/// Tests for the scripts in the preview profile of the API. These start from
/// the true models, so that a change in a model or in the conversion of JSON
/// into XML is not left unnoticed.
/// </summary>
public sealed partial class ApiPreviewProfileTest
{
    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRegex();

    private static CadmusPreviewer GetPreviewer() =>
        new(new StandardRenderingFactoryProvider().GetFactory(
            TestHelper.LoadResourceText("ApiPreviewProfile.json")), null);

    private static string RenderFragment<T>(T fragment)
        where T : ITextLayerFragment, new()
    {
        TokenTextLayerPart<T> part = new();
        part.Fragments.Add(fragment);
        return GetPreviewer().RenderFragmentJson(
            JsonSerializer.Serialize(part, _options), 0,
            new CadmusRendererContext { Source = new Item() });
    }

    private static string GetText(string html) => SpaceRegex().Replace(
        TagRegex().Replace(html, ""), " ").Trim();

    [Fact]
    public void Apparatus_AllData_Rendered()
    {
        string html = RenderFragment(new ApparatusLayerFragment
        {
            Location = "1.2",
            Entries =
            [
                new ApparatusEntry
                {
                    Value = "illud", Tag = "mg", Subrange = "1",
                    Note = "fort. recte",
                    Witnesses =
                    [
                        new AnnotatedValue { Value = "O", Note = "a.c." },
                        new AnnotatedValue { Value = "G" }
                    ],
                    Authors =
                    [
                        new LocAnnotatedValue { Value = "Ellis", Note = "dub." }
                    ]
                },
                new ApparatusEntry
                {
                    Type = ApparatusEntryType.AdditionBefore, Value = "et"
                },
                new ApparatusEntry
                {
                    Type = ApparatusEntryType.AdditionAfter, Value = "que"
                },
                new ApparatusEntry
                {
                    Witnesses = [new AnnotatedValue { Value = "R" }]
                },
                new ApparatusEntry
                {
                    Type = ApparatusEntryType.Note, Note = "locus desperatus"
                }
            ]
        });

        Assert.Equal("1.2mg 1 illud fort. recte O a.c. G Ellis dub. " +
            "| ante lemma et | post lemma que | del. R | locus desperatus",
            GetText(html));
        // required by the filter extracting the lemma
        Assert.Contains("<location>1.2</location>", html);
    }

    [Fact]
    public void Apparatus_NoOptionalData_NoEmptyElements()
    {
        string html = RenderFragment(new ApparatusLayerFragment
        {
            Location = "1.2",
            Entries = [new ApparatusEntry { Value = "x" }]
        });
        Assert.Equal("<location>1.2</location>" +
            "<span class=\"apparatus-value\">x</span>", html.Trim());
    }

    [Fact]
    public void Comment_AllData_Rendered()
    {
        string html = RenderFragment(new CommentLayerFragment
        {
            Location = "1.2",
            Tag = "scholarly",
            Text = "A *text*",
            Categories = ["cat1", "cat2"],
            References =
            [
                new DocReference
                {
                    Type = "book", Tag = "rt", Citation = "Hom. Il. 1,2",
                    Note = "rn"
                }
            ],
            Links =
            [
                new AssertedCompositeId
                {
                    Target = new PinTarget
                    {
                        Gid = "http://x.org/1", Label = "web"
                    },
                    Tag = "lt", Scope = "ls", Note = "ln",
                    Assertion = new Assertion { Rank = 2, Note = "an" }
                },
                new AssertedCompositeId
                {
                    Target = new PinTarget { Gid = "P1/x", Label = "inner" }
                }
            ],
            Keywords =
            [
                new IndexKeyword
                {
                    IndexId = "ix", Language = "eng", Value = "kw"
                }
            ]
        });

        foreach (string expected in new[]
        {
            "scholarly", "A <em>text</em>", "cat1", "cat2", "book", "rt",
            "Hom. Il. 1,2", "rn", "lt", "ls", "ln", "R2", "an", "inner",
            "ix", "English", "kw",
            "<a href=\"http://x.org/1\" target=\"_blank\">web</a>"
        })
        {
            Assert.Contains(expected, html);
        }
    }

    [Fact]
    public void Note_AllData_Rendered()
    {
        string html = GetPreviewer().RenderPartJson(JsonSerializer.Serialize(
            new NotePart { Tag = "tg", Text = "A *note*" }, _options),
            new CadmusRendererContext { Source = new Item() });
        Assert.Contains("tg", html);
        Assert.Contains("A <em>note</em>", html);
    }
}
