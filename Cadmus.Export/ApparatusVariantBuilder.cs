using Cadmus.Philology.Parts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Cadmus.Export;

/// <summary>
/// Builder of the variants of an apparatus fragment. When a witness has
/// variants for different words of the text in more entries, these are
/// combined in a single variant, so that it is the true text of the witness.
/// </summary>
/// <remarks>The entries of a witness are combined only when all of them have
/// a subrange, these subranges have no word in common, and both the notes
/// about the witness and the tags of the entries are the same. In any other
/// case they might be alternatives, like the text before and after a
/// correction, and the witness stays in each of them. Authors are never
/// combined, as their conjectures might be independent.</remarks>
public sealed class ApparatusVariantBuilder
{
    /// <summary>
    /// Gets or sets the separator between the text and an addition before or
    /// after it.
    /// </summary>
    public string? AdditionSeparator { get; set; } =
        ApparatusReading.DEFAULT_SEPARATOR;

    /// <summary>
    /// Gets or sets the optional function used to get the ID to use for a
    /// witness from the ID found in the entry. A null or empty result means
    /// that the witness must be ignored.
    /// </summary>
    public Func<string?, string?>? WitnessResolver { get; set; }

    private sealed record Span(int Index, int Start, int End);

    /// <summary>
    /// Builds the variants of the specified fragment.
    /// </summary>
    /// <param name="fragment">The fragment.</param>
    /// <param name="text">The text the fragment refers to.</param>
    /// <param name="lemmaIndex">The index of the entry used as the lemma, or
    /// -1 if none. This is always included in the result.</param>
    /// <returns>The variants, in the order of their (first) entry. Entries
    /// which are just a note are included.</returns>
    /// <exception cref="ArgumentNullException">fragment or text</exception>
    public IList<ApparatusVariant> Build(ApparatusLayerFragment fragment,
        string text, int lemmaIndex = -1)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        ArgumentNullException.ThrowIfNull(text);

        List<ApparatusEntry> entries = fragment.Entries;
        List<List<string>> witnesses = [.. entries.Select(GetWitnesses)];

        // combined witnesses by the indexes of their entries
        List<(List<Span> Spans, List<string> Witnesses)> groups = [];

        foreach (string witness in witnesses.SelectMany(w => w)
            .Distinct().ToList())
        {
            List<Span>? spans = GetCombinableSpans(entries, witnesses,
                witness, text);
            if (spans == null) continue;

            // entries equal to the base text add nothing
            List<Span> changes = [.. spans.Where(
                s => !IsBaseText(entries[s.Index], text))];

            // leave the witness in a single entry, or in none if combined
            int? target = changes.Count switch
            {
                0 => spans.Any(s => s.Index == lemmaIndex)
                    ? lemmaIndex : spans.Min(s => s.Index),
                1 => changes[0].Index,
                _ => null
            };
            foreach (Span span in spans.Where(s => s.Index != target))
                witnesses[span.Index].Remove(witness);

            if (target == null) AddToGroup(groups, changes, witness);
        }

        List<ApparatusVariant> variants = [];
        for (int i = 0; i < entries.Count; i++)
        {
            if (i == lemmaIndex || witnesses[i].Count > 0 ||
                !IsReplaced(entries[i], text))
            {
                variants.Add(new ApparatusVariant([i],
                    ApparatusReading.Get(entries[i], text, AdditionSeparator),
                    witnesses[i]));
            }

            foreach ((List<Span> spans, List<string> ids) in groups.Where(
                g => g.Spans.Min(s => s.Index) == i))
            {
                variants.Add(new ApparatusVariant(
                    [.. spans.Select(s => s.Index).Order()],
                    CombineReadings(entries, spans, text), ids));
            }
        }
        return variants;
    }

    private string? ResolveWitness(string? id) =>
        WitnessResolver != null ? WitnessResolver(id) : id;

    private List<string> GetWitnesses(ApparatusEntry entry) =>
        ApparatusReading.IsReading(entry)
            ? [.. entry.Witnesses.Select(w => ResolveWitness(w.Value))
                .Where(id => !string.IsNullOrEmpty(id)).Distinct()!]
            : [];

    private bool IsBaseText(ApparatusEntry entry, string text) =>
        entry.IsAccepted ||
        ApparatusReading.Get(entry, text, AdditionSeparator) == text;

    /// <summary>
    /// Determines whether an entry without witnesses is fully represented by
    /// other variants.
    /// </summary>
    private bool IsReplaced(ApparatusEntry entry, string text)
    {
        // this is the case only of an entry which lost its witnesses
        if (GetWitnesses(entry).Count == 0 || entry.Authors.Count > 0)
            return false;

        // notes are also in the combined variant, unless the entry adds
        // nothing to it
        return string.IsNullOrEmpty(entry.Note) || !IsBaseText(entry, text);
    }

    /// <summary>
    /// Gets the portions of text of all the entries of a witness, sorted by
    /// their position, or null if they cannot be combined.
    /// </summary>
    private List<Span>? GetCombinableSpans(List<ApparatusEntry> entries,
        List<List<string>> witnesses, string witness, string text)
    {
        List<Span> spans = [];
        string? note = null, tag = null;

        for (int i = 0; i < entries.Count; i++)
        {
            if (!witnesses[i].Contains(witness)) continue;

            ApparatusEntry entry = entries[i];
            if (!ApparatusReading.TryGetSubrange(entry.Subrange, text,
                out int start, out int end))
            {
                return null;
            }

            string entryNote = string.Join("\n", entry.Witnesses
                .Where(w => ResolveWitness(w.Value) == witness)
                .Select(w => w.Note).Where(n => !string.IsNullOrEmpty(n))
                .Distinct());
            string entryTag = entry.Tag ?? "";
            if (spans.Count > 0 && (entryNote != note || entryTag != tag))
                return null;
            note = entryNote;
            tag = entryTag;

            spans.Add(new Span(i, start, end));
        }
        if (spans.Count < 2) return null;

        spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        for (int i = 1; i < spans.Count; i++)
            if (spans[i].Start < spans[i - 1].End) return null;

        return spans;
    }

    private static void AddToGroup(
        List<(List<Span> Spans, List<string> Witnesses)> groups,
        List<Span> spans, string witness)
    {
        int i = groups.FindIndex(g => g.Spans.SequenceEqual(spans));
        if (i == -1) groups.Add((spans, [witness]));
        else groups[i].Witnesses.Add(witness);
    }

    private string CombineReadings(List<ApparatusEntry> entries,
        List<Span> spans, string text)
    {
        // start from the last one, so that the words before it, and thus
        // the subranges still to be used, do not change
        string result = text;
        for (int i = spans.Count - 1; i >= 0; i--)
        {
            result = ApparatusReading.Get(entries[spans[i].Index], result,
                AdditionSeparator) ?? "";
        }
        return result;
    }
}
