using Cadmus.General.Parts;
using Cadmus.Philology.Parts;
using Fusi.Tools.Data;
using Proteus.Core.Text;
using Proteus.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace Cadmus.Export.ML.Renderers;

/// <summary>
/// TEI app element rendition helper. This ensures that <c>app</c> has only
/// the content allowed by the TEI schema: a single <c>lem</c> before any other
/// element, whatever the order of entries, any other accepted entry being a
/// <c>rdg</c> (when no entry is accepted, <c>lem</c> is the one equal to the
/// base text, if any); <c>note</c> rather than <c>witDetail</c> for the note of an
/// author; and just a note, rather than an empty <c>rdg</c>, for an entry being
/// just a note.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="TeiAppHelper"/> class.
/// </remarks>
/// <param name="options">The options.</param>
/// <exception cref="ArgumentNullException">options</exception>
public class TeiAppHelper(XmlTextTreeRendererOptions options)
{
    private readonly XmlTextTreeRendererOptions _options =
        options ?? throw new ArgumentNullException(nameof(options));

    private CadmusRendererContext? _context;
    private TreeNode<ExportedSegment>? _tree;

    /// <summary>
    /// Do not output @n attribute for <c>app</c>, <c>lem</c>, and <c>rdg</c>.
    /// </summary>
    public bool NoNAttribute { get; set; }

    /// <summary>
    /// True to render <c>witDetail</c> as a child of <c>lem</c>/<c>rdg</c>
    /// rather than as a sibling (which is the recommended option).
    /// </summary>
    public bool WitDetailAsChild { get; set; }

    /// <summary>
    /// The separator between the text and an addition before or after it.
    /// The default is a space; use null or empty for none.
    /// </summary>
    public string? AdditionSeparator { get; set; } =
        ApparatusReading.DEFAULT_SEPARATOR;

    /// <summary>
    /// The optional replacements for the identifiers of witnesses. A witness
    /// with an empty replacement is ignored.
    /// </summary>
    public IDictionary<string, string>? WitReplacements { get; set; }

    /// <summary>
    /// The optional replacements for the identifiers of authors. An author
    /// with an empty replacement is ignored.
    /// </summary>
    public IDictionary<string, string>? AuthReplacements { get; set; }

    /// <summary>
    /// Configures the specified context.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="tree">The tree.</param>
    /// <exception cref="ArgumentNullException">context or tree</exception>
    public void Configure(CadmusRendererContext context,
        TreeNode<ExportedSegment> tree)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _tree = tree ?? throw new ArgumentNullException(nameof(tree));
    }

    private void EnsureConfigured()
    {
        if (_context == null)
            throw new InvalidOperationException("Context not set for TEI helper");

        if (_tree == null)
            throw new InvalidOperationException("Tree not set for TEI helper");
    }

    private void AddWitDetail(string attrName, string? witOrResp,
        string sourceId, string detail, XElement lemOrRdg)
    {
        // witDetail
        XElement witDetail = new(NamespaceOptions.TEI +
            (attrName == "resp" ? "note" : "witDetail"), detail);
        if (WitDetailAsChild) lemOrRdg.Add(witDetail);
        else lemOrRdg.Parent!.Add(witDetail);

        // @target=lem or rdg ID
        string local = lemOrRdg.Name.LocalName;
        int targetId = _context!.MapSourceId(local, sourceId);
        lemOrRdg.SetAttributeValue(_options.ResolvePrefixedName("xml:id"),
            $"{local}{targetId}");
        witDetail.SetAttributeValue("target", $"#{local}{targetId}");

        // @wit or @resp
        if (witOrResp != null)
            witDetail.SetAttributeValue(attrName, $"#{witOrResp}");
    }

    /// <summary>
    /// Creates a new helper with the specified options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The helper.</returns>
    /// <exception cref="ArgumentNullException">options</exception>
    public static TeiAppHelper Create(AppLinearTextTreeRendererOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return new TeiAppHelper(options)
        {
            NoNAttribute = options.NoNAttribute,
            WitDetailAsChild = options.WitDetailAsChild,
            AdditionSeparator = options.AdditionSeparator,
            WitReplacements = options.WitReplacements,
            AuthReplacements = options.AuthReplacements
        };
    }

    /// <summary>
    /// Determines whether the specified entry is a reading of the text,
    /// either accepted or not, rather than just a note about it.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>True if it is a reading.</returns>
    /// <exception cref="ArgumentNullException">entry</exception>
    public static bool IsReading(ApparatusEntry entry)
    {
        return ApparatusReading.IsReading(entry);
    }

    private static string? Resolve(string? id,
        IDictionary<string, string>? replacements) =>
        id != null && replacements?.TryGetValue(id, out string? value) == true
            ? value : id;

    /// <summary>
    /// Gets the distinct identifiers of the specified witnesses, after
    /// applying <see cref="WitReplacements"/>.
    /// </summary>
    /// <param name="ids">The source identifiers.</param>
    /// <returns>The identifiers.</returns>
    /// <exception cref="ArgumentNullException">ids</exception>
    public IEnumerable<string> ResolveWitnesses(IEnumerable<string?> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return ids.Select(id => Resolve(id, WitReplacements))
            .Where(id => !string.IsNullOrEmpty(id)).Distinct()!;
    }

    /// <summary>
    /// Joins the specified identifiers into a list of pointers separated by
    /// spaces. Null or empty identifiers are ignored.
    /// </summary>
    /// <param name="ids">The identifiers.</param>
    /// <returns>The pointers, empty if none.</returns>
    public static string JoinPointers(IEnumerable<string?> ids) =>
        string.Join(" ", ids.Where(id => !string.IsNullOrEmpty(id))
            .Select(id => "#" + id));

    private XElement BuildNoteElement(ApparatusEntry entry, int entryIndex)
    {
        // witDetail requires @wit, so use it only for witnesses
        string wit = JoinPointers(
            ResolveWitnesses(entry.Witnesses.Select(w => w.Value)));
        string resp = JoinPointers(entry.Authors
            .Select(a => Resolve(a.Value, AuthReplacements)).Distinct());

        XElement note = new(NamespaceOptions.TEI +
            (wit.Length > 0 ? "witDetail" : "note"),
            string.IsNullOrEmpty(entry.Note) ? entry.Value : entry.Note);
        if (!NoNAttribute) note.SetAttributeValue("n", entryIndex + 1);
        if (!string.IsNullOrEmpty(entry.Tag))
            note.SetAttributeValue("type", entry.Tag);
        if (wit.Length > 0) note.SetAttributeValue("wit", wit);
        if (resp.Length > 0) note.SetAttributeValue("resp", resp);

        foreach (string? detail in entry.Witnesses.Select(w => w.Note)
            .Concat(entry.Authors.Select(a => a.Note))
            .Where(n => !string.IsNullOrEmpty(n)))
        {
            note.Add($" ({detail})");
        }
        return note;
    }

    private void AddWitOrResp(string sourceId, ApparatusEntry entry,
        IReadOnlyCollection<string> witnesses, bool hasAuthors,
        XElement lemOrRdg)
    {
        List<string> wit = [];
        foreach (AnnotatedValue av in entry.Witnesses)
        {
            string? id = Resolve(av.Value, WitReplacements);
            if (string.IsNullOrEmpty(id) || !witnesses.Contains(id)) continue;

            if (!wit.Contains(id)) wit.Add(id);
            if (!string.IsNullOrEmpty(av.Note))
                AddWitDetail("wit", id, sourceId, av.Note, lemOrRdg);
        }

        List<string> resp = [];
        foreach (LocAnnotatedValue lav in hasAuthors ? entry.Authors : [])
        {
            string? id = Resolve(lav.Value, AuthReplacements);
            if (string.IsNullOrEmpty(id)) continue;

            if (!resp.Contains(id)) resp.Add(id);
            if (!string.IsNullOrEmpty(lav.Note))
                AddWitDetail("resp", id, sourceId, lav.Note, lemOrRdg);
        }

        if (wit.Count > 0)
            lemOrRdg.SetAttributeValue("wit", JoinPointers(wit));
        if (resp.Count > 0)
            lemOrRdg.SetAttributeValue("resp", JoinPointers(resp));
    }

    /// <summary>
    /// Builds the <c>app</c> element to be embedded in the text in place of
    /// the specified nodes. As it replaces them, the element always has a
    /// <c>lem</c> with their text, even when there is no accepted entry; and
    /// each end of line in this text is marked with <c>lb</c>.
    /// </summary>
    /// <param name="partId">The identifier of the part, used to build unique
    /// identifiers for the elements which need it.</param>
    /// <param name="fragment">The apparatus fragment</param>
    /// <param name="frIndex">Index of the fragment in its layer part.</param>
    /// <param name="nodes">The nodes linked to the fragment.</param>
    /// <param name="lineNumber">The number of the line of the first node.
    /// </param>
    /// <param name="zeroVarType">The value for the type attribute to add to
    /// <c>rdg</c> elements for zero-variants, i.e. variants with no text
    /// meaning an omission. If null, no attribute will be added.</param>
    /// <returns>The element built.</returns>
    /// <exception cref="ArgumentNullException">partId, fragment or nodes
    /// </exception>
    public XElement BuildEmbeddedAppElement(string partId,
        ApparatusLayerFragment fragment, int frIndex,
        IList<TreeNode<ExportedSegment>> nodes, int lineNumber,
        string? zeroVarType = null)
    {
        ArgumentNullException.ThrowIfNull(partId);
        ArgumentNullException.ThrowIfNull(fragment);
        ArgumentNullException.ThrowIfNull(nodes);

        // the lemma is the text with its line ends
        List<object> lemma = [];
        for (int i = 0; i < nodes.Count; i++)
        {
            lemma.Add(nodes[i].Data?.Text ?? "");
            if (i + 1 < nodes.Count && nodes[i].Data?.HasFeature(
                ExportedSegment.F_EOL_TAIL) == true)
            {
                XElement lb = new(NamespaceOptions.TEI + "lb");
                lineNumber++;
                if (!NoNAttribute) lb.SetAttributeValue("n", lineNumber);
                lemma.Add(lb);
            }
        }

        XElement app = BuildAppElement(partId, fragment, frIndex,
            FragmentLinkTable.JoinText(nodes), lemma, zeroVarType);

        // never lose the base text
        if (app.Element(NamespaceOptions.TEI + "lem") == null)
            app.AddFirst(new XElement(NamespaceOptions.TEI + "lem", lemma));

        return app;
    }

    /// <summary>
    /// Builds the <c>app</c> element from the specified apparatus fragment,
    /// linked to the specified text.
    /// </summary>
    /// <param name="partId">The identifier of the part, used to build unique
    /// identifiers for the elements which need it.</param>
    /// <param name="fragment">The apparatus fragment</param>
    /// <param name="frIndex">Index of the fragment in its layer part.</param>
    /// <param name="text">The text linked to the fragment.</param>
    /// <param name="zeroVarType">The value for the type attribute to add to
    /// <c>rdg</c> elements for zero-variants, i.e. variants with no text
    /// meaning an omission. If null, no attribute will be added.</param>
    /// <returns>The element built.</returns>
    /// <exception cref="ArgumentNullException">partId, fragment or text
    /// </exception>
    public XElement BuildAppElement(string partId,
        ApparatusLayerFragment fragment, int frIndex, string text,
        string? zeroVarType)
    {
        ArgumentNullException.ThrowIfNull(partId);
        ArgumentNullException.ThrowIfNull(fragment);
        ArgumentNullException.ThrowIfNull(text);

        return BuildAppElement(partId, fragment, frIndex, text, text,
            zeroVarType);
    }

    /// <summary>
    /// Finds the index of the entry to be rendered as <c>lem</c>: this is the
    /// first accepted entry, or, when there is none, the first entry whose
    /// reading is equal to the base text.
    /// </summary>
    private int FindLemmaIndex(ApparatusLayerFragment fragment, string text)
    {
        int index = fragment.Entries.FindIndex(e => e.IsAccepted);
        return index == -1 && text.Length > 0
            ? fragment.Entries.FindIndex(e => IsReading(e) &&
                ApparatusReading.Get(e, text, AdditionSeparator) == text)
            : index;
    }

    private XElement BuildAppElement(string partId,
        ApparatusLayerFragment fragment, int frIndex, string text,
        object lemma, string? zeroVarType)
    {
        EnsureConfigured();

        // app @n="FRINDEX+1"
        XElement app = new(NamespaceOptions.TEI + "app");
        if (!NoNAttribute)
            app.SetAttributeValue("n", frIndex + 1);

        // app @type="TAG"
        if (!string.IsNullOrEmpty(fragment.Tag))
            app.SetAttributeValue("type", fragment.Tag);

        // only one entry is lem, and comes before the others
        int lemIndex = FindLemmaIndex(fragment, text);
        ApparatusVariantBuilder builder = new()
        {
            AdditionSeparator = AdditionSeparator,
            WitnessResolver = id => Resolve(id, WitReplacements)
        };
        IEnumerable<ApparatusVariant> variants =
            builder.Build(fragment, text, lemIndex);
        if (lemIndex > 0)
        {
            variants = variants.OrderBy(
                v => v.IsCombined || v.EntryIndexes[0] != lemIndex);
        }

        // for each variant, got from one or more entries
        foreach (ApparatusVariant variant in variants)
        {
            int entryIndex = variant.EntryIndexes[0];
            ApparatusEntry entry = fragment.Entries[entryIndex];
            bool isLemma = !variant.IsCombined && entryIndex == lemIndex;

            // a note is not a reading
            if (!IsReading(entry))
            {
                app.Add(BuildNoteElement(entry, entryIndex));
                continue;
            }

            // if it has a variant render rdg, else render lem
            XElement lemOrRdg = new(NamespaceOptions.TEI +
                (isLemma ? "lem" : "rdg"),
                isLemma || (!variant.IsCombined && entry.IsAccepted)
                    ? lemma
                    : variant.Text);

            // add @type if tag
            if (!string.IsNullOrEmpty(entry.Tag))
                lemOrRdg.SetAttributeValue("type", entry.Tag);

            // add @type if zero variant
            if (zeroVarType != null && !entry.IsAccepted &&
                string.IsNullOrEmpty(variant.Text))
            {
                string? type = lemOrRdg.Attribute("type")?.Value;
                if (type != null)
                    lemOrRdg.SetAttributeValue("type", type + " " + zeroVarType);
                else
                    lemOrRdg.SetAttributeValue("type", zeroVarType);
            }

            // rdg or lem @n="ENTRY_INDEX+1", one for each entry
            if (!NoNAttribute)
            {
                lemOrRdg.SetAttributeValue("n", string.Join(" ",
                    variant.EntryIndexes.Select(i => i + 1)));
            }
            app.Add(lemOrRdg);

            // rdg or lem @type="TAG"
            if (!string.IsNullOrEmpty(entry.Tag))
                lemOrRdg.SetAttributeValue("type", entry.Tag);

            // rdg or lem/note
            foreach (string note in variant.EntryIndexes
                .Select(i => fragment.Entries[i].Note)
                .Where(n => !string.IsNullOrEmpty(n)).Distinct()!)
            {
                lemOrRdg.Add(new XElement(NamespaceOptions.TEI + "note",
                    note));
            }

            // rdg or lem/@wit or @resp
            AddWitOrResp($"{partId}/{frIndex}." +
                string.Join("+", variant.EntryIndexes), entry,
                variant.Witnesses, !variant.IsCombined, lemOrRdg);
        }

        return app;
    }
}
