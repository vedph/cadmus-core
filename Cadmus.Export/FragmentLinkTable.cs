using Cadmus.Core;
using Fusi.Tools.Data;
using Proteus.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Cadmus.Export;

/// <summary>
/// The links between the fragments of the layers of an item and the segments
/// of its text. This is built once from a text tree: each segment linked to
/// at least one fragment gets its own unique identifier, and each fragment
/// gets the ordered list of its segments. All the renderers of a stand-off
/// output get their identifiers from here, so that those used in the layers
/// always match those used in the text.
/// </summary>
/// <remarks>Usually you get this table from
/// <see cref="CadmusRendererContext.GetFragmentLinks"/>.</remarks>
public sealed class FragmentLinkTable
{
    /// <summary>
    /// The name of the context's map used for segments identifiers. This is
    /// also the prefix of each identifier.
    /// </summary>
    public const string MAP_NAME = "seg";

    private readonly Dictionary<TreeNode<ExportedSegment>, string> _ids =
        new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, List<TreeNode<ExportedSegment>>>
        _segments = [];

    /// <summary>
    /// Gets the tree this table was built from.
    /// </summary>
    public TreeNode<ExportedSegment> Tree { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="FragmentLinkTable"/>
    /// class.
    /// </summary>
    /// <param name="tree">The text tree, after applying all its filters.
    /// </param>
    /// <param name="context">The context, used to map identifiers.</param>
    /// <exception cref="ArgumentNullException">tree or context</exception>
    public FragmentLinkTable(TreeNode<ExportedSegment> tree,
        CadmusRendererContext context)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(context);

        Tree = tree;
        string itemId = (context.Source as IItem)?.Id ?? "";
        HashSet<string> sourceIds = [];

        tree.Traverse(node =>
        {
            // nothing to link in blank lines
            if (string.IsNullOrEmpty(node.Data?.Text)) return true;

            List<string> fragmentIds =
            [
                .. node.Data.Payloads?.OfType<AnnotatedTextRange>()
                    .SelectMany(r => r.FragmentIds).Distinct() ?? []
            ];
            if (fragmentIds.Count == 0) return true;

            // filters can split a node into nodes with the same ID
            string baseId = $"{itemId}/{node.Id}";
            string sourceId = baseId;
            int n = 1;
            while (!sourceIds.Add(sourceId)) sourceId = $"{baseId}.{++n}";

            _ids[node] = MAP_NAME + context.MapSourceId(MAP_NAME, sourceId);

            foreach (string id in fragmentIds)
            {
                if (!_segments.TryGetValue(id,
                    out List<TreeNode<ExportedSegment>>? nodes))
                {
                    _segments[id] = nodes = [];
                }
                nodes.Add(node);
            }
            return true;
        });
    }

    /// <summary>
    /// Gets the identifier of the segment in the specified node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The identifier (e.g. <c>seg1</c>), or null if the node is
    /// not linked to any fragment.</returns>
    /// <exception cref="ArgumentNullException">node</exception>
    public string? GetSegmentId(TreeNode<ExportedSegment> node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _ids.GetValueOrDefault(node);
    }

    /// <summary>
    /// Gets the identifiers of the segments linked to the specified fragment,
    /// in their text order.
    /// </summary>
    /// <param name="fragmentId">The fragment identifier, with form
    /// <c>typeId:roleId@index</c>.</param>
    /// <returns>The identifiers, or an empty list if none.</returns>
    /// <exception cref="ArgumentNullException">fragmentId</exception>
    public IList<string> GetSegmentIds(string fragmentId)
    {
        ArgumentNullException.ThrowIfNull(fragmentId);

        return _segments.TryGetValue(fragmentId,
            out List<TreeNode<ExportedSegment>>? nodes)
            ? [.. nodes.Select(n => _ids[n])]
            : [];
    }

    /// <summary>
    /// Gets the text linked to the specified fragment. When this spans for
    /// more lines, they are separated by a space.
    /// </summary>
    /// <param name="fragmentId">The fragment identifier, with form
    /// <c>typeId:roleId@index</c>.</param>
    /// <returns>The text, empty if none.</returns>
    /// <exception cref="ArgumentNullException">fragmentId</exception>
    public string GetText(string fragmentId)
    {
        ArgumentNullException.ThrowIfNull(fragmentId);

        if (!_segments.TryGetValue(fragmentId,
            out List<TreeNode<ExportedSegment>>? nodes))
        {
            return "";
        }

        return JoinText(nodes);
    }

    /// <summary>
    /// Joins the text of the specified nodes, separating lines with a space.
    /// </summary>
    /// <param name="nodes">The nodes.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException">nodes</exception>
    public static string JoinText(IEnumerable<TreeNode<ExportedSegment>> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        StringBuilder sb = new();
        bool lineEnd = false;
        foreach (TreeNode<ExportedSegment> node in nodes)
        {
            string text = node.Data?.Text?.Replace('\n', ' ') ?? "";
            if (lineEnd && !text.StartsWith(' ') &&
                sb.Length > 0 && sb[^1] != ' ')
            {
                sb.Append(' ');
            }
            sb.Append(text);
            lineEnd = node.Data?.HasFeature(ExportedSegment.F_EOL_TAIL) == true;
        }
        return sb.ToString();
    }
}
