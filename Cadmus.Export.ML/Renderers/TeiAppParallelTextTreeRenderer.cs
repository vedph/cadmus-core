using Cadmus.General.Parts;
using Cadmus.Philology.Parts;
using Fusi.Tools.Configuration;
using Fusi.Tools.Data;
using Proteus.Core.Text;
using Proteus.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace Cadmus.Export.ML.Renderers;

/// <summary>
/// TEI parallel segmentation renderer, for a text with a single apparatus
/// layer. The output is like that of <see cref="TeiAppLinearTextTreeRenderer"/>,
/// but each <c>app</c> has all the witnesses, so that the full text of each of
/// them can be got from it. In fact, an apparatus usually reports only the
/// variants discarded from the base text; so, a witness without a variant at
/// some point is assumed to agree with the base text there, and is added to
/// its <c>lem</c>.
/// <para>This uses the base text in a linear tree. If the tree has branches
/// (e.g. because it was built by a filter merging versions into it), its first
/// branch is used.</para>
/// <para>Tag: <c>it.vedph.text-tree-renderer.tei-app-parallel</c>.</para>
/// </summary>
/// <seealso cref="TeiAppTextTreeRenderer" />
[Tag("it.vedph.text-tree-renderer.tei-app-parallel")]
public sealed class TeiAppParallelTextTreeRenderer : TeiAppTextTreeRenderer,
    IConfigurable<TeiAppParallelTextTreeRendererOptions>
{
    /// <summary>
    /// The key of the optional context data with the identifiers of all the
    /// witnesses for the item being rendered, separated by spaces. This can
    /// be set by a context supplier when witnesses vary among items, and
    /// has precedence over the options.
    /// </summary>
    public const string CONTEXT_WITNESSES_KEY = "witnesses";

    private TeiAppParallelTextTreeRendererOptions _parallelOptions = new();
    private List<string> _witnesses = [];

    /// <summary>
    /// Configures this renderer with the specified options.
    /// </summary>
    /// <param name="options">The options.</param>
    public void Configure(TeiAppParallelTextTreeRendererOptions options)
    {
        _parallelOptions = options ?? new();
        Options = _parallelOptions;
    }

    /// <summary>
    /// Gets the nodes with the base text, i.e. those in the first branch of
    /// the tree.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <returns>The nodes.</returns>
    protected override IList<TreeNode<ExportedSegment>> GetTextNodes(
        TreeNode<ExportedSegment> tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        List<TreeNode<ExportedSegment>> nodes = [];
        TreeNode<ExportedSegment>? node = tree;
        while (node != null)
        {
            if (node.Data?.Text != null) nodes.Add(node);
            node = node.HasChildren ? node.Children[0] : null;
        }
        return nodes;
    }

    /// <summary>
    /// Collects the witnesses of the item.
    /// </summary>
    /// <param name="part">The apparatus part, if any.</param>
    /// <param name="context">The rendering context.</param>
    protected override void OnRendering(
        TokenTextLayerPart<ApparatusLayerFragment>? part,
        CadmusRendererContext context)
    {
        if (_parallelOptions.NoImplicitWitnesses)
        {
            _witnesses = [];
            return;
        }

        IEnumerable<string?> ids;
        if (context.Data.TryGetValue(CONTEXT_WITNESSES_KEY, out object? value))
        {
            ids = (value?.ToString() ?? "").Split((char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);
        }
        else if (_parallelOptions.Witnesses?.Count > 0)
        {
            ids = _parallelOptions.Witnesses;
        }
        else
        {
            ids = part?.Fragments.SelectMany(f => f.Entries)
                .SelectMany(e => e.Witnesses).Select(w => w.Value) ?? [];
        }
        _witnesses = [.. Helper.ResolveWitnesses(ids)];
    }

    /// <summary>
    /// Adds to <c>lem</c> all the witnesses which have no reading in the
    /// fragment.
    /// </summary>
    /// <param name="app">The element.</param>
    /// <param name="fragment">The apparatus fragment.</param>
    /// <param name="context">The rendering context.</param>
    protected override void OnAppBuilt(XElement app,
        ApparatusLayerFragment fragment, CadmusRendererContext context)
    {
        HashSet<string> explicitIds = [.. Helper.ResolveWitnesses(
            fragment.Entries.Where(TeiAppHelper.IsReading)
                .SelectMany(e => e.Witnesses).Select(w => w.Value))];

        string implicitIds = TeiAppHelper.JoinPointers(
            _witnesses.Where(w => !explicitIds.Contains(w)));
        if (implicitIds.Length == 0) return;

        XElement lem = app.Element(NamespaceOptions.TEI + "lem")!;
        string? wit = lem.Attribute("wit")?.Value;
        lem.SetAttributeValue("wit", string.IsNullOrEmpty(wit)
            ? implicitIds : wit + " " + implicitIds);
    }
}

/// <summary>
/// Options for <see cref="TeiAppParallelTextTreeRenderer"/>.
/// </summary>
/// <seealso cref="AppLinearTextTreeRendererOptions" />
public class TeiAppParallelTextTreeRendererOptions :
    AppLinearTextTreeRendererOptions
{
    /// <summary>
    /// Gets or sets the identifiers of all the witnesses of the text. If not
    /// set, these are collected from the apparatus of each item. Set them
    /// when some witnesses may have no variant at all in an item.
    /// </summary>
    public IList<string>? Witnesses { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether only the witnesses explicitly
    /// found in an apparatus entry should be rendered. Set this to true when
    /// you can't assume that the other witnesses agree with the base text.
    /// </summary>
    public bool NoImplicitWitnesses { get; set; }
}
