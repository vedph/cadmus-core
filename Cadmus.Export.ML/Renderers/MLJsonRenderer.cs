using Cadmus.Export.Renderers;
using Fusi.Tools.Data;
using Proteus.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace Cadmus.Export.ML.Renderers;

/// <summary>
/// Base class for JSON renderers targeting markup languages. This adds
/// more specialized shared logic to <see cref="CadmusJsonRenderer"/>.
/// </summary>
/// <seealso cref="CadmusJsonRenderer" />
public abstract class MLJsonRenderer : CadmusJsonRenderer
{
    /// <summary>
    /// Finds the tree nodes representing the boundaries for the specified
    /// fragment, ensuring that only contiguous nodes are detected.
    /// </summary>
    /// <param name="prefix">The fragment prefix (typeId:roleId@FrIndex).</param>
    /// <param name="tree">The text tree root node.</param>
    /// <returns>Tuple with first and last node, which might be the same if
    /// the text spans for a single node.</returns>
    public static (TreeNode<ExportedSegment> First, TreeNode<ExportedSegment> Last)?
        FindFragmentBounds(string prefix, TreeNode<ExportedSegment> tree)
    {
        // find the first and last nodes having any fragment ID starting with prefix
        TreeNode<ExportedSegment>? firstNode = null;
        TreeNode<ExportedSegment>? lastNode = null;
        bool foundFirstNode = false;
        bool inFragmentSequence = false;

        tree.Traverse(node =>
        {
            AnnotatedTextRange? range =
                CadmusTextTreeBuilder.GetSegmentFirstRange(node.Data);
            if (range == null) return true;

            bool matchesPrefix = range.FragmentIds.Any(
                s => IsFragmentId(s, prefix));

            // if we found a node matching the prefix
            if (matchesPrefix)
            {
                // first matching node in the tree
                if (firstNode == null)
                {
                    firstNode = node;
                    lastNode = node;
                    foundFirstNode = true;
                    inFragmentSequence = true;
                }
                // subsequent matching node in a contiguous sequence
                else if (inFragmentSequence)
                {
                    lastNode = node;
                }
                // found a new matching node after the sequence was broken
                else if (foundFirstNode)
                {
                    // we already have a sequence and found a non-contiguous
                    // matching node; stop traversing since we only want the
                    // first contiguous sequence
                    return false;
                }
            }
            // if we found a node that doesn't match the prefix and we already 
            // had started collecting a sequence
            else if (foundFirstNode && inFragmentSequence)
            {
                // end of contiguous sequence
                inFragmentSequence = false;
            }

            return true;
        });

        if (firstNode != null && lastNode == null) return (firstNode, firstNode);

        return firstNode != null ? (firstNode, lastNode!) : null;
    }

    private static bool IsFragmentId(string id, string prefix)
    {
        // the prefix might be followed by a suffix, but not by other digits:
        // e.g. prefix x@1 matches x@1 and x@1.0, but not x@10
        return id.StartsWith(prefix, StringComparison.Ordinal) &&
            (id.Length == prefix.Length ||
             !char.IsAsciiDigit(prefix[^1]) ||
             !char.IsAsciiDigit(id[prefix.Length]));
    }

    /// <summary>
    /// Adds the pointers to the text linked to a fragment to the specified
    /// element, using attribute <c>from</c> for the first (or unique) segment
    /// and <c>to</c> for the last one.
    /// </summary>
    /// <param name="fragmentId">The fragment identifier.</param>
    /// <param name="element">The target element.</param>
    /// <param name="links">The links.</param>
    /// <param name="context">The rendering context.</param>
    /// <returns>False if the fragment is not linked to any text.</returns>
    /// <exception cref="ArgumentNullException">any of the arguments is null
    /// </exception>
    public static bool AddTextPointers(string fragmentId, XElement element,
        FragmentLinkTable links, CadmusRendererContext context)
    {
        ArgumentNullException.ThrowIfNull(fragmentId);
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(context);

        IList<string> ids = links.GetSegmentIds(fragmentId);
        if (ids.Count == 0) return false;

        element.SetAttributeValue("from", $"{context.TextUri}#{ids[0]}");
        if (ids.Count > 1)
            element.SetAttributeValue("to", $"{context.TextUri}#{ids[^1]}");
        return true;
    }
}
