using Cadmus.Core;
using Cadmus.Export.Renderers;
using Cadmus.General.Parts;
using Cadmus.Philology.Parts;
using Fusi.Tools.Data;
using Proteus.Rendering;
using Proteus.Text.Xml;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace Cadmus.Export.ML.Renderers;

/// <summary>
/// Base class for the renderers embedding a single apparatus layer into the
/// text. Each apparatus fragment is rendered with an <c>app</c> element, in
/// place of the text it refers to. Derived classes can change the nodes used
/// for the text, the source of the apparatus, and each <c>app</c> element.
/// </summary>
public abstract class TeiAppTextTreeRenderer : CadmusTextTreeRenderer
{
    private AppLinearTextTreeRendererOptions? _options;
    private TeiAppHelper? _helper;

    /// <summary>
    /// Gets or sets the options. Setting them also sets the templates for
    /// groups.
    /// </summary>
    protected AppLinearTextTreeRendererOptions Options
    {
        get => _options ??= new AppLinearTextTreeRendererOptions();
        set
        {
            _options = value ?? throw new ArgumentNullException(nameof(value));
            _helper = null;
            GroupHeadTemplate = value.GroupHeadTemplate;
            GroupTailTemplate = value.GroupTailTemplate;
        }
    }

    /// <summary>
    /// Gets the helper used to build <c>app</c> elements.
    /// </summary>
    protected TeiAppHelper Helper => _helper ??= TeiAppHelper.Create(Options);

    private XElement AddBlock(XElement root, XName name, IItem item, int y)
    {
        XElement block = new(name,
            Options.NoItemSource
                ? null
                : new XAttribute("source",
                    TeiItemComposer.ITEM_ID_PREFIX + item.Id),
            Options.NoNAttribute
                ? null
                : new XAttribute("n", y));
        root.Add(block);
        return block;
    }

    private static int? GetFragmentIndex(TreeNode<ExportedSegment> node,
        string? prefix)
    {
        string? id = prefix != null
            ? CadmusTextTreeBuilder.GetFragmentIdWithPrefix(node.Data, prefix)
            : null;
        return id != null ? CadmusTextTreeBuilder.GetFragmentIndex(id) : null;
    }

    private static Dictionary<int, List<TreeNode<ExportedSegment>>>
        CollectFragmentNodes(IList<TreeNode<ExportedSegment>> nodes,
        string? prefix)
    {
        Dictionary<int, List<TreeNode<ExportedSegment>>> frNodes = [];
        foreach (TreeNode<ExportedSegment> node in nodes)
        {
            int? index = GetFragmentIndex(node, prefix);
            if (index == null) continue;

            if (!frNodes.TryGetValue(index.Value,
                out List<TreeNode<ExportedSegment>>? list))
            {
                frNodes[index.Value] = list = [];
            }
            list.Add(node);
        }
        return frNodes;
    }

    /// <summary>
    /// Gets the nodes with the base text from the specified tree, in their
    /// order. This implementation gets all the nodes having some text.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <returns>The nodes.</returns>
    protected virtual IList<TreeNode<ExportedSegment>> GetTextNodes(
        TreeNode<ExportedSegment> tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        List<TreeNode<ExportedSegment>> nodes = [];
        tree.Traverse(node =>
        {
            if (node.Data?.Text != null) nodes.Add(node);
            return true;
        });
        return nodes;
    }

    /// <summary>
    /// Gets the apparatus layer part from the specified item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The part, or null if not found.</returns>
    protected virtual TokenTextLayerPart<ApparatusLayerFragment>?
        GetApparatusPart(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Parts.FirstOrDefault(p =>
            p.TypeId == "it.vedph.token-text-layer" &&
            p.RoleId == "fr.it.vedph.apparatus")
            as TokenTextLayerPart<ApparatusLayerFragment>;
    }

    /// <summary>
    /// Invoked before rendering an item. Override it to collect the data
    /// required by <see cref="OnAppBuilt"/>.
    /// </summary>
    /// <param name="part">The apparatus part, if any.</param>
    /// <param name="context">The rendering context.</param>
    protected virtual void OnRendering(
        TokenTextLayerPart<ApparatusLayerFragment>? part,
        CadmusRendererContext context)
    {
    }

    /// <summary>
    /// Invoked when an <c>app</c> element has been built, and before adding
    /// it to the output. Override it to change this element.
    /// </summary>
    /// <param name="app">The element, always having a <c>lem</c> child.</param>
    /// <param name="fragment">The apparatus fragment.</param>
    /// <param name="context">The rendering context.</param>
    protected virtual void OnAppBuilt(XElement app,
        ApparatusLayerFragment fragment, CadmusRendererContext context)
    {
    }

    /// <summary>
    /// Renders the specified tree.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="context">The rendering context.</param>
    /// <returns>Rendition.</returns>
    /// <exception cref="ArgumentNullException">tree or context</exception>
    protected override string DoCadmusRender(TreeNode<ExportedSegment> tree,
        CadmusRendererContext context)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(context);

        // configure the helper
        TeiAppHelper tei = Helper;
        tei.Configure(context, tree);

        // get the root element name
        XName rootName = Options.ResolvePrefixedName(Options.RootElement);

        // get the block name
        string blockType = "default";
        if (context.Data.TryGetValue(
            Proteus.Rendering.XmlTextTreeRendererOptions.CONTEXT_BLOCK_TYPE_KEY,
            out object? value))
        {
            blockType = value as string ?? "default";
        }

        XName blockName = Options.ResolvePrefixedName(
            Options.BlockElements[blockType]);

        // get text part
        IPart? textPart = context.GetTextPart();
        if (textPart == null) return "";    // should not happen

        // get apparatus layer part
        IItem item = (IItem)context.Source!;
        TokenTextLayerPart<ApparatusLayerFragment>? layerPart =
            GetApparatusPart(item);
        OnRendering(layerPart, context);

        // calculate the apparatus fragment ID prefix
        // (like "it.vedph.token-text-layer:fr.it.vedph.comment@")
        string? prefix = layerPart != null
            ? CadmusTextTreeBuilder.GetFragmentPrefixFor(layerPart) : null;

        // create root element
        XElement root = new(rootName);
        int y = 1;
        XElement block = AddBlock(root, blockName, item, y);

        IList<TreeNode<ExportedSegment>> textNodes = GetTextNodes(tree);

        // collect the nodes linked to each fragment: these can be more than
        // one, e.g. when the fragment crosses the end of a line
        Dictionary<int, List<TreeNode<ExportedSegment>>> frNodes =
            CollectFragmentNodes(textNodes, prefix);

        // traverse nodes and build the XML
        HashSet<int> rendered = [];
        bool isBlockPending = false;
        foreach (TreeNode<ExportedSegment> node in textNodes)
        {
            int? frIndex = GetFragmentIndex(node, prefix);

            // all the nodes of a fragment are rendered with the first one
            if (frIndex != null && rendered.Contains(frIndex.Value))
                continue;

            if (isBlockPending)
            {
                block = AddBlock(root, blockName, item, y);
                isBlockPending = false;
            }

            bool isLineEnd = node.Data?.HasFeature(
                ExportedSegment.F_EOL_TAIL) == true;

            if (frIndex != null)
            {
                // app
                List<TreeNode<ExportedSegment>> nodes = frNodes[frIndex.Value];
                ApparatusLayerFragment fragment =
                    layerPart!.Fragments[frIndex.Value];
                XElement app = tei.BuildEmbeddedAppElement(textPart.Id,
                    fragment, frIndex.Value, nodes, y,
                    Options.ZeroVariantType);
                OnAppBuilt(app, fragment, context);
                block.Add(app);
                rendered.Add(frIndex.Value);

                // if app included more lines, go on with the last one, but
                // only if there is something else to render. When app ends
                // with its line, there is always another line after it
                if (nodes.Count > 1)
                {
                    int lineEnds = nodes.Count(n => n.Data!.HasFeature(
                        ExportedSegment.F_EOL_TAIL));
                    y += lineEnds;
                    if (nodes[^1].Data!.HasFeature(ExportedSegment.F_EOL_TAIL))
                        block = AddBlock(root, blockName, item, y);
                    else
                        isBlockPending = lineEnds > 0;
                    continue;
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(node.Data?.Text))
                    block.Add(node.Data.Text);
            }

            // open a new block if needed
            if (isLineEnd) block = AddBlock(root, blockName, item, ++y);
        }

        return Options.IsRootIncluded
            ? root.ToString(Options.IsIndented
                ? SaveOptions.OmitDuplicateNamespaces
                : SaveOptions.OmitDuplicateNamespaces |
                  SaveOptions.DisableFormatting)
            : string.Concat(root.Nodes().Select(
            node => node.ToString(Options.IsIndented
            ? SaveOptions.OmitDuplicateNamespaces
            : SaveOptions.OmitDuplicateNamespaces |
                SaveOptions.DisableFormatting)));
    }
}
