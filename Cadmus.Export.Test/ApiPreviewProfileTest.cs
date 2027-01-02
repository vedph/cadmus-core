using Cadmus.Core;
using Cadmus.Core.Config;
using Cadmus.Core.Layers;
using Cadmus.Core.Storage;
using Cadmus.Export.Config;
using Cadmus.General.Parts;
using Cadmus.Philology.Parts;
using Cadmus.Refs.Bricks;
using System;
using System.Collections.Generic;
using System.Reflection;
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

    /// <summary>
    /// Repository having only the thesauri for languages and apparatus tags.
    /// </summary>
    public class ThesaurusRepositoryProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod,
            object?[]? args)
        {
            switch (targetMethod?.Name)
            {
                case nameof(ICadmusRepository.GetThesaurus):
                    string id = (string)args![0]!;
                    Thesaurus thesaurus = new(id);
                    if (id == "apparatus-tags@en")
                        thesaurus.AddEntry(new ThesaurusEntry("mg", "margin"));
                    else if (id == "comment-keyword-languages@en")
                        thesaurus.AddEntry(new ThesaurusEntry("eng", "English"));
                    else
                        return null;
                    return thesaurus;
                case nameof(ICadmusRepository.GetItem):
                    return null;
                default:
                    throw new NotSupportedException(targetMethod?.Name);
            }
        }
    }

    private static CadmusPreviewer GetPreviewer() =>
        new(new StandardRenderingFactoryProvider().GetFactory(
            TestHelper.LoadResourceText("ApiPreviewProfile.json")), null);

    private static CadmusRendererContext GetContext() => new()
    {
        Source = new Item(),
        Repository = DispatchProxy
            .Create<ICadmusRepository, ThesaurusRepositoryProxy>()
    };

    private static string RenderPart(IPart part) =>
        GetPreviewer().RenderPartJson(
            JsonSerializer.Serialize(part, part.GetType(), _options),
            GetContext());

    private static string RenderFragment<T>(T fragment)
        where T : ITextLayerFragment, new()
    {
        TokenTextLayerPart<T> part = new();
        part.Fragments.Add(fragment);
        return GetPreviewer().RenderFragmentJson(
            JsonSerializer.Serialize(part, _options), 0, GetContext());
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

        Assert.Equal("1.2 margin 1 illud fort. recte O a.c. G Ellis dub. " +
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
        Assert.Equal("<div class=\"pv apparatus\">" +
            "<location>1.2</location> " +
            "<span class=\"apparatus-value\">x</span></div>", html.Trim());
    }

    [Fact]
    public void Fragment_LayerWithRole_RenderedByFragmentType()
    {
        TokenTextLayerPart<CommentLayerFragment> part = new();
        part.Fragments.Add(new CommentLayerFragment
        {
            Location = "1.2", Text = "hello"
        });
        part.RoleId += ":scholarly";
        Assert.Contains("hello", GetPreviewer().RenderFragmentJson(
            JsonSerializer.Serialize(part, _options), 0, GetContext()));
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
            "<a href=\"http://x.org/1\""
        })
        {
            Assert.Contains(expected, html);
        }
    }

    [Fact]
    public void Note_AllData_Rendered()
    {
        string html = RenderPart(
            new NotePart { Tag = "tg", Text = "A *note*" });
        Assert.Contains("tg", html);
        Assert.Contains("A <em>note</em>", html);
    }

    public static IEnumerable<TheoryDataRow<IPart, string>> GetParts()
    {
        DocReference reference = new() { Type = "book", Citation = "Rossi" };

        MetadataPart metadata = new();
        metadata.Metadata.Add(new Metadatum { Name = "eid", Value = "x1" });
        yield return new(metadata, "eid x1");

        CategoriesPart categories = new();
        categories.Categories.Add("c1");
        yield return new(categories, "c1");

        DocReferencesPart references = new();
        references.References.Add(reference);
        yield return new(references, "book Rossi");

        // the keys of notes are not valid XML names
        FlagsPart flags = new();
        flags.Flags.Add("1 a");
        flags.Notes = new() { ["1 a"] = "checked" };
        yield return new(flags, "1 a checked");

        HistoricalDatePart date = new();
        date.Date = Fusi.Antiquity.Chronology.HistoricalDate.Parse("63 BC")!;
        date.References = [reference];
        yield return new(date, "63 BC book Rossi");

        yield return new(new NotePart(), "");
    }

    [Theory]
    [MemberData(nameof(GetParts), DisableDiscoveryEnumeration = true)]
    public void GeneralPart_Rendered(IPart part, string expected)
    {
        // ignore titles and symbols, keeping the order of data
        string text = GetText(RenderPart(part).Replace("<", " <"));
        int i = 0;
        foreach (string token in expected.Split(' ',
            StringSplitOptions.RemoveEmptyEntries))
        {
            i = text.IndexOf(token, i, StringComparison.Ordinal);
            Assert.True(i > -1, $"{token} not found in order in: {text}");
            i += token.Length;
        }
        if (expected.Length == 0) Assert.Empty(text);
    }

    [Fact]
    public void AllRenderers_EmptyData_NoErrorsNorMarkers()
    {
        CadmusRenderingFactory factory = new StandardRenderingFactoryProvider()
            .GetFactory(TestHelper.LoadResourceText("ApiPreviewProfile.json"));
        int count = 0;
        foreach (string key in GetPreviewer().GetJsonRendererKeys())
        {
            // this also compiles the script
            IJsonRenderer renderer = factory.GetJsonRenderer(key)!;
            string html = renderer.Render("{}", GetContext());
            Assert.DoesNotContain("<_", html);
            count++;
        }
        Assert.Equal(60, count);
    }
}
