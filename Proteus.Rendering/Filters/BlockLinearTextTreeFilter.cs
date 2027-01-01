using Fusi.Tools.Configuration;
using Fusi.Tools.Data;
using Microsoft.Extensions.Logging;
using System;

namespace Proteus.Rendering.Filters;

/// <summary>
/// A text tree filter which works on "linear" trees, i.e. those trees having
/// a single branch, to split nodes at every occurrence of a LF character.
/// <para>
/// A linear tree has a blank root node, and then each substring of a text
/// is a child node. So segments "A", "BC", "DE", "F" are represented by a
/// root with blank data payload, and 4 descendants: "A" is child of root,
/// "BC" is child of "A", "DE" is child of "BC", and "F" is child of F.
/// </para>
/// <para>
/// The purpose of the filter is removing any LF from nodes while marking
/// the previous node as the last in a line. So, when the LF is inside the
/// node's payload, the node must be split accordingly.
/// Whenever a node is split, the resulting nodes have the same payload except
/// for the text; the original node text is copied only up to the LF excluded;
/// a new node with text past LF is added if this text is not empty, and this
/// new right-half node becomes the child of the left-half node and the parent
/// of what was the child of the original node.
/// Any nodes containing only a LF will be removed, and their parents will be
/// marked with the <see cref="ExportedSegment.F_EOL_TAIL"/> feature.
/// A blank line, even at the start of the text, becomes a node with an empty
/// text and the same feature, so that there is always one line end per LF.
/// So, after applying this filter, no node will ever include a LF in its text.
/// </para>
/// <para>Note that nodes split preserve their original ID and label (and
/// IsExpanded, even if this has no meaning here and it's not used), so e.g.
/// <c>one↵two</c> with ID=3 will be split into <c>one</c> and <c>two</c>,
/// both with ID=3 and label=<c>one↵two</c>.</para>
/// <para>Tag: <c>it.vedph.text-tree-filter.block-linear</c>.</para>
/// </summary>
/// <seealso cref="ITextTreeFilter" />
[Tag("it.vedph.text-tree-filter.block-linear")]
public sealed class BlockLinearTextTreeFilter : ITextTreeFilter
{
    /// <summary>
    /// The optional logger.
    /// </summary>
    public ILogger? Logger { get; set; }

    private static TreeNode<ExportedSegment> CreatePart(
        TreeNode<ExportedSegment> node, string text, bool isLineEnd)
    {
        TreeNode<ExportedSegment> part = new(node.Data!.Clone())
        {
            Id = node.Id,
            Label = node.Label,
            IsExpanded = node.IsExpanded,
        };
        part.Data!.Text = text;
        if (isLineEnd)
            part.Data.AddFeature(ExportedSegment.F_EOL_TAIL, "1", true);
        return part;
    }

    /// <summary>
    /// Assigns IDs to all the nodes not having one, using an autonumber value
    /// starting from the max ID in the tree + 1. This is used to assign IDs
    /// to newly created nodes, thus ensuring that all the nodes have one and
    /// IDs are unique within the tree.
    /// </summary>
    /// <param name="root">The root.</param>
    private static void AssignNodeIds(TreeNode<ExportedSegment> root)
    {
        // first pass gets max node ID
        int maxId = 0;
        root.Traverse(node =>
        {
            if (!string.IsNullOrEmpty(node.Id))
            {
                int n = int.Parse(node.Id);
                if (maxId < n) maxId = n;
            }
            return true;
        });

        // assign IDs to all the nodes without it
        root.Traverse(node =>
        {
            if (string.IsNullOrEmpty(node.Id))
                node.Id = $"{++maxId}";
            return true;
        });
    }

    /// <summary>
    /// Applies this filter to the specified tree, generating a new tree.
    /// </summary>
    /// <param name="tree">The tree's root node.</param>
    /// <param name="source">The source being rendered.</param>
    /// <returns>
    /// The root node of the new tree.
    /// </returns>
    /// <exception cref="ArgumentNullException">tree</exception>
    public TreeNode<ExportedSegment> Apply(TreeNode<ExportedSegment> tree,
        object? source = null)
    {
        ArgumentNullException.ThrowIfNull(tree);

        TreeNode<ExportedSegment> root = tree.Clone(false, false);
        TreeNode<ExportedSegment> current = root;

        // true if the current node was already ended by a LF. The feature
        // is not enough to tell it, because when building the tree it is
        // added to nodes whose LF is still to come in the next node
        bool isEnded = false;

        void Append(TreeNode<ExportedSegment> node)
        {
            current.AddChild(node);
            current = node;
        }

        tree.Traverse(node =>
        {
            if (node.Data?.Text == null || node == tree) return true;

            // no LF: just copy the node
            if (!node.Data.Text.Contains('\n'))
            {
                Append(new TreeNode<ExportedSegment>
                {
                    Id = node.Id,
                    Label = node.Label,
                    IsExpanded = node.IsExpanded,
                    Data = node.Data
                });
                isEnded = false;
                return true;
            }

            // each part except the last one is followed by a LF
            string[] parts = node.Data.Text.Split('\n');
            foreach (string part in parts[..^1])
            {
                // a LF without text ends the current node, unless this is
                // the root or was already ended: then, it's a blank line
                if (part.Length == 0 && !isEnded && current != root)
                {
                    current.Data!.AddFeature(
                        ExportedSegment.F_EOL_TAIL, "1", true);
                }
                else
                {
                    Append(CreatePart(node, part, true));
                }
                isEnded = true;
            }

            if (parts[^1].Length > 0)
            {
                Append(CreatePart(node, parts[^1], false));
                isEnded = false;
            }
            return true;
        });

        AssignNodeIds(root);

        return root;
    }
}
