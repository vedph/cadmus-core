using Cadmus.Core;
using Fusi.Tools.Data;
using Microsoft.Extensions.Logging;
using Proteus.Rendering;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cadmus.Export.ML;

/// <summary>
/// Base class for TEI standoff item composers. This deals with text items,
/// using an <see cref="ITextPartFlattener"/> to flatten it with all its
/// layers, and an <see cref="ITextTreeRenderer{String}"/> to render the resulting
/// text blocks into XML. It then uses a number of <see cref="IJsonRenderer"/>'s
/// to render each layer's fragment in its own XML document. So, ultimately
/// this produces several XML documents, one for the base text and as many
/// documents as its layers.
/// <para>Only the layers having a renderer are included in the output. Before
/// being rendered, each of their fragments gets the pointers to the text as
/// additional properties: see <see cref="P_TARGET"/>, <see cref="P_FROM"/>,
/// <see cref="P_TO"/>, and <see cref="P_KEY"/>.</para>
/// </summary>
/// <seealso cref="ItemComposer" />
public abstract class TeiOffItemComposer : ItemComposer
{
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// The text flow metadata key (<c>flow-key</c>).
    /// </summary>
    public const string M_FLOW_KEY = "flow-key";

    /// <summary>
    /// The layer identifier (<c>layer-id</c>). This is from the renderer
    /// context layer ID mappings.
    /// </summary>
    public const string M_LAYER_ID = "layer-id";

    /// <summary>
    /// The name of the property added to each fragment with its ID
    /// (<c>_key</c>).
    /// </summary>
    public const string P_KEY = "_key";

    /// <summary>
    /// The name of the property added to each fragment with the pointers to
    /// all its text segments, separated by spaces (<c>_target</c>).
    /// </summary>
    public const string P_TARGET = "_target";

    /// <summary>
    /// The name of the property added to each fragment with the pointer to
    /// its first text segment (<c>_from</c>).
    /// </summary>
    public const string P_FROM = "_from";

    /// <summary>
    /// The name of the property added to each fragment with the pointer to
    /// its last text segment, only when it has more than one
    /// (<c>_to</c>).
    /// </summary>
    public const string P_TO = "_to";

    /// <summary>
    /// Initializes a new instance of the <see cref="TeiOffItemComposer"/>
    /// class.
    /// </summary>
    protected TeiOffItemComposer()
    {
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };
    }

    private static string GetRendererKey(IPart layerPart) =>
        $"{layerPart.TypeId}{CadmusPreviewer.RENDERER_KEY_SEPARATOR}" +
        layerPart.RoleId;

    /// <summary>
    /// Gets the URI of the document with the text, as seen from those with
    /// the layers. This implementation returns an empty string, for text and
    /// layers in the same document.
    /// </summary>
    /// <returns>The URI, without fragment.</returns>
    protected virtual string GetTextUri() => "";

    /// <summary>
    /// Determines whether the specified layer part must be included in the
    /// text tree. Layers without a renderer are excluded, so that the text
    /// has no segments without annotations.
    /// </summary>
    /// <param name="part">The layer part.</param>
    /// <returns>True to include the layer.</returns>
    protected override bool IsLayerIncluded(IPart part) =>
        base.IsLayerIncluded(part) &&
        JsonRenderers.ContainsKey(GetRendererKey(part));

    private string GetLayerJson(IPart layerPart, FragmentLinkTable links)
    {
        // use the part's own type, or its fragments would be lost
        JsonNode root = JsonSerializer.SerializeToNode(layerPart,
            layerPart.GetType(), _jsonOptions)!;

        if (root["fragments"] is JsonArray fragments)
        {
            string prefix = CadmusTextTreeBuilder.GetFragmentPrefixFor(layerPart);
            for (int i = 0; i < fragments.Count; i++)
            {
                if (fragments[i] is not JsonObject fragment) continue;

                string id = prefix + i;
                fragment[P_KEY] = id;

                IList<string> ids = links.GetSegmentIds(id);
                if (ids.Count == 0)
                {
                    Logger?.LogWarning("Fragment {FragmentId} of item " +
                        "{ItemId} is not linked to any text",
                        id, layerPart.ItemId);
                    continue;
                }

                string uri = Context.TextUri + "#";
                fragment[P_TARGET] = uri + string.Join(" " + uri, ids);
                fragment[P_FROM] = uri + ids[0];
                if (ids.Count > 1) fragment[P_TO] = uri + ids[^1];
            }
        }
        return root.ToJsonString(_jsonOptions);
    }

    /// <summary>
    /// Composes the output from the specified item.
    /// </summary>
    /// <returns>Composition result or null.</returns>
    protected override void DoCompose()
    {
        if (Output == null || TextTreeRenderer == null || Context.Source == null)
            return;

        IItem item = (IItem)Context.Source;

        // build text tree
        TreeNode<ExportedSegment>? tree = BuildTextTree(item);
        if (tree == null) return;

        // link the text to its layers
        Context.TextUri = GetTextUri();
        FragmentLinkTable links = Context.GetFragmentLinks(tree);

        // render text from tree
        string? result = TextTreeRenderer.Render(tree, Context);
        if (!string.IsNullOrEmpty(result))
            WriteOutput(PartBase.BASE_TEXT_ROLE_ID, result);

        // render layers
        foreach (IPart layerPart in GetLayerParts(item))
        {
            if (!IsLayerIncluded(layerPart)) continue;

            // render layer
            IJsonRenderer renderer = JsonRenderers[GetRendererKey(layerPart)];
            result = renderer.Render(GetLayerJson(layerPart, links),
                Context, tree);

            // write output
            WriteOutput(layerPart.RoleId!, result);
        }
    }
}

#region TeiStandoffItemComposerOptions
/// <summary>
/// Base options for TEI standoff item composers.
/// </summary>
public class TeiOffItemComposerOptions
{
    /// <summary>
    /// Gets or sets the optional text head. This is written at the start
    /// of the text flow. Its value can include placeholders in curly
    /// braces, corresponding to any of the metadata keys defined in
    /// the item composer's context.
    /// </summary>
    public string? TextHead { get; set; }

    /// <summary>
    /// Gets or sets the optional text tail. This is written at the end
    /// of the text flow. Its value can include placeholders in curly
    /// braces, corresponding to any of the metadata keys defined in
    /// the item composer's context.
    /// </summary>
    public string? TextTail { get; set; }

    /// <summary>
    /// Gets or sets the optional layer head. This is written at the start
    /// of each layer flow. Its value can include placeholders in curly
    /// braces, corresponding to any of the metadata keys defined in
    /// the item composer's context.
    /// </summary>
    public string? LayerHead { get; set; }

    /// <summary>
    /// Gets or sets the optional layer tail. This is written at the end
    /// of each layer flow. Its value can include placeholders in curly
    /// braces, corresponding to any of the metadata keys defined in
    /// the item composer's context.
    /// </summary>
    public string? LayerTail { get; set; }

    /// <summary>
    /// Gets or sets the URI of the document with the text, to be prepended
    /// to all the pointers from layers to text. When null (the default), this
    /// is determined by the composer, e.g. from the name of the text file.
    /// </summary>
    public string? TextUri { get; set; }

    private static string GetHeader(string title, string? encoding = null)
    {
        string nl = Environment.NewLine;
        return "<TEI xmlns=\"http://www.tei-c.org/ns/1.0\">" + nl +
            "<teiHeader>" + nl +
            "<fileDesc>" + nl +
            $"<titleStmt><title>{title}</title></titleStmt>" + nl +
            "<publicationStmt><p>Generated by Cadmus.</p></publicationStmt>" +
            nl +
            "<sourceDesc><p>Cadmus database.</p></sourceDesc>" + nl +
            "</fileDesc>" + nl +
            (encoding != null
                ? $"<encodingDesc>{encoding}</encodingDesc>" + nl : "") +
            "</teiHeader>" + nl;
    }

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="TeiOffItemComposerOptions"/> class.
    /// </summary>
    public TeiOffItemComposerOptions()
    {
        string nl = Environment.NewLine;
        TextHead = GetHeader("Text") + "<text>" + nl + "<body>" + nl;
        TextTail = nl + "</body>" + nl + "</text>" + nl + "</TEI>";
        LayerHead = GetHeader("Layer {" + TeiOffItemComposer.M_FLOW_KEY + "}",
            "<variantEncoding method=\"double-end-point\" " +
            "location=\"external\"/>") + "<standOff>" + nl;
        LayerTail = nl + "</standOff>" + nl + "</TEI>";
    }
}
#endregion
