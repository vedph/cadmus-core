using Cadmus.Philology.Parts;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Cadmus.Export.Test;

public sealed class ApparatusVariantBuilderTest
{
    private const string TEXT = "de nominibus dubiis";

    /// <summary>
    /// Gets an entry with the specified witnesses, separated by space, each
    /// with an optional note after a colon.
    /// </summary>
    private static ApparatusEntry GetEntry(string? value, string? subrange,
        string witnesses) => new()
        {
            Value = value,
            Subrange = subrange,
            Witnesses = [.. witnesses.Split(' ',
                StringSplitOptions.RemoveEmptyEntries).Select(w =>
                {
                    string[] parts = w.Split(':');
                    return new AnnotatedValue
                    {
                        Value = parts[0],
                        Note = parts.Length > 1 ? parts[1] : null
                    };
                })]
        };

    private static string Build(ApparatusVariantBuilder builder,
        int lemmaIndex, params ApparatusEntry[] entries)
    {
        IList<ApparatusVariant> variants = builder.Build(
            new ApparatusLayerFragment { Entries = [.. entries] }, TEXT,
            lemmaIndex);
        return string.Join("; ", variants.Select(v =>
            string.Join("+", v.EntryIndexes) + "=" + v.Text + "|" +
            string.Join(" ", v.Witnesses)));
    }

    private static string Build(params ApparatusEntry[] entries) =>
        Build(new ApparatusVariantBuilder(), -1, entries);

    [Fact]
    public void Build_DifferentWords_Combined()
    {
        Assert.Equal("0=a nominibus dubiis|B; 0+1=a nominibus dubii|A; " +
            "1=de nominibus dubii|C", Build(
                GetEntry("a", "1", "A B"), GetEntry("dubii", "3", "A C")));
    }

    [Fact]
    public void Build_SameVariants_SingleCombination()
    {
        // entries without other witnesses are no longer needed
        Assert.Equal("0+1=a nominibus dubii|A B", Build(
            GetEntry("dubii", "3", "A B"), GetEntry("a", "1", "B A")));
    }

    [Fact]
    public void Build_OmissionAndAddition_Combined()
    {
        ApparatusEntry addition = GetEntry("et", "3", "A");
        addition.Type = ApparatusEntryType.AdditionBefore;

        Assert.Equal("0+1+2=x et dubiis|A", Build(
            GetEntry("x", "1", "A"), GetEntry(null, "2", "A"), addition));
    }

    [Theory]
    // the same word, e.g. before and after correction
    [InlineData("1", "A", null, "1", "A", null)]
    [InlineData("1-2", "A", null, "2-3", "A", null)]
    // the whole text
    [InlineData("1", "A", null, null, "A", null)]
    [InlineData(null, "A", null, null, "A", null)]
    // not valid
    [InlineData("1", "A", null, "4", "A", null)]
    // different notes or tags
    [InlineData("1", "A:a.c.", null, "3", "A", null)]
    [InlineData("1", "A:a.c.", null, "3", "A:p.c.", null)]
    [InlineData("1", "A", "margin", "3", "A", null)]
    // different witnesses
    [InlineData("1", "A", null, "3", "B", null)]
    public void Build_Alternatives_NotCombined(string? subrange1, string wit1,
        string? tag1, string? subrange2, string wit2, string? tag2)
    {
        ApparatusEntry entry1 = GetEntry("x", subrange1, wit1);
        entry1.Tag = tag1;
        ApparatusEntry entry2 = GetEntry("y", subrange2, wit2);
        entry2.Tag = tag2;

        IList<ApparatusVariant> variants = new ApparatusVariantBuilder()
            .Build(new ApparatusLayerFragment { Entries = [entry1, entry2] },
                TEXT);

        Assert.Equal(2, variants.Count);
        Assert.All(variants, v => Assert.False(v.IsCombined));
        Assert.All(variants, v => Assert.Single(v.Witnesses));
    }

    [Fact]
    public void Build_SameNotesAndTags_Combined()
    {
        ApparatusEntry entry1 = GetEntry("a", "1", "A:mg");
        ApparatusEntry entry2 = GetEntry("dubii", "3", "A:mg");
        entry1.Tag = entry2.Tag = "margin";
        Assert.Equal("0+1=a nominibus dubii|A", Build(entry1, entry2));
    }

    [Fact]
    public void Build_EntryEqualToText_AddsNothing()
    {
        // A is in the lemma only for its first word
        ApparatusEntry lemma = GetEntry("de", "1", "A B");
        Assert.Equal($"0={TEXT}|B; 1=de nominibus dubii|A",
            Build(new ApparatusVariantBuilder(), 0, lemma,
                GetEntry("dubii", "3", "A")));

        // the lemma is never removed
        lemma = GetEntry("de", "1", "A");
        Assert.Equal($"0={TEXT}|; 1=de nominibus dubii|A",
            Build(new ApparatusVariantBuilder(), 0, lemma,
                GetEntry("dubii", "3", "A")));

        // all the entries are equal to the text: keep the lemma
        Assert.Equal($"1={TEXT}|A", Build(new ApparatusVariantBuilder(), 1,
            GetEntry("dubiis", "3", "A"), GetEntry("de", "1", "A")));
    }

    [Fact]
    public void Build_EntryEqualToTextWithNote_NoteKept()
    {
        ApparatusEntry entry = GetEntry("de", "1", "A");
        entry.Note = "sic";
        Assert.Equal($"0={TEXT}|; 1=de nominibus dubii|A",
            Build(entry, GetEntry("dubii", "3", "A")));
    }

    [Fact]
    public void Build_Authors_NotCombined()
    {
        ApparatusEntry entry1 = GetEntry("a", "1", "A");
        entry1.Authors.Add(new LocAnnotatedValue { Value = "Ellis" });
        ApparatusEntry entry2 = GetEntry("dubii", "3", "A");
        entry2.Authors.Add(new LocAnnotatedValue { Value = "Ellis" });

        // entries are kept because of their author
        Assert.Equal("0=a nominibus dubiis|; 0+1=a nominibus dubii|A; " +
            "1=de nominibus dubii|", Build(entry1, entry2));
    }

    [Fact]
    public void Build_NoteEntry_Kept()
    {
        ApparatusEntry note = GetEntry(null, null, "A");
        note.Type = ApparatusEntryType.Note;
        note.Note = "hi";

        IList<ApparatusVariant> variants = new ApparatusVariantBuilder()
            .Build(new ApparatusLayerFragment
            {
                Entries = [GetEntry("a", "1", "A"), note,
                    GetEntry("dubii", "3", "A")]
            }, TEXT);

        Assert.Equal(["0,2", "1"], variants.Select(
            v => string.Join(",", v.EntryIndexes)));
    }

    [Fact]
    public void Build_ResolvedWitnesses_Combined()
    {
        ApparatusVariantBuilder builder = new()
        {
            WitnessResolver = id => id == "X" ? null : id?[..1]
        };
        Assert.Equal("0+1=a nominibus dubii|O", Build(builder, -1,
            GetEntry("a", "1", "O O1"), GetEntry("dubii", "3", "O2 X")));
    }
}
