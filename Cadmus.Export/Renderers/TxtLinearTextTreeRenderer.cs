using Fusi.Tools.Configuration;
using Fusi.Tools.Data;
using Proteus.Rendering;
using System;
using System.Text;

namespace Cadmus.Export.Renderers;

/// <summary>
/// Plain text renderer for linear trees. This outputs the text of each node,
/// adding a line end after each node with the
/// <see cref="ExportedSegment.F_EOL_TAIL"/> feature, and an item end after
/// the last one. Annotations are ignored. When the tree has more branches,
/// only the first one (i.e. the base text) is rendered.
/// <para>Tag: <c>it.vedph.text-tree-renderer.txt-linear</c>.</para>
/// </summary>
/// <seealso cref="CadmusTextTreeRenderer" />
/// <seealso cref="ICadmusTextTreeRenderer" />
[Tag("it.vedph.text-tree-renderer.txt-linear")]
public sealed class TxtLinearTextTreeRenderer : CadmusTextTreeRenderer,
    IConfigurable<TxtLinearTextTreeRendererOptions>
{
    private TxtLinearTextTreeRendererOptions _options = new();

    /// <summary>
    /// Configures this renderer with the specified options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <exception cref="ArgumentNullException">options</exception>
    public void Configure(TxtLinearTextTreeRendererOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        GroupHeadTemplate = options.GroupHeadTemplate;
        GroupTailTemplate = options.GroupTailTemplate;
    }

    /// <summary>
    /// Renders the specified tree.
    /// </summary>
    /// <param name="tree">The root node of the text tree.</param>
    /// <param name="context">The renderer context.</param>
    /// <returns>Plain text.</returns>
    /// <exception cref="ArgumentNullException">tree or context</exception>
    protected override string DoCadmusRender(TreeNode<ExportedSegment> tree,
        CadmusRendererContext context)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(context);

        StringBuilder sb = new();
        TreeNode<ExportedSegment>? node = tree;
        while (node != null)
        {
            TreeNode<ExportedSegment>? next = node.FirstChild;

            // LFs are found in the text only when it was not split into lines
            sb.Append(node.Data?.Text?.Replace("\n", _options.LineEnd));

            // in this case the line end is at the start of the next node
            if (node.Data?.HasFeature(ExportedSegment.F_EOL_TAIL) == true &&
                next?.Data?.Text?.StartsWith('\n') != true)
            {
                sb.Append(_options.LineEnd);
            }
            node = next;
        }
        sb.Append(_options.ItemEnd);

        return sb.ToString();
    }
}

/// <summary>
/// Options for <see cref="TxtLinearTextTreeRenderer"/>.
/// </summary>
public class TxtLinearTextTreeRendererOptions
{
    /// <summary>
    /// Gets or sets the text to add at the end of each line except the last
    /// one. Default is a newline. Use e.g. a space to join lines.
    /// </summary>
    public string? LineEnd { get; set; } = Environment.NewLine;

    /// <summary>
    /// Gets or sets the text to add at the end of each item. Default is
    /// a newline.
    /// </summary>
    public string? ItemEnd { get; set; } = Environment.NewLine;

    /// <summary>
    /// Gets or sets the template of the text to add at the start of each
    /// group of items. Its placeholders in curly braces correspond to the
    /// metadata in the context.
    /// </summary>
    public string? GroupHeadTemplate { get; set; }

    /// <summary>
    /// Gets or sets the template of the text to add at the end of each
    /// group of items. Its placeholders in curly braces correspond to the
    /// metadata in the context.
    /// </summary>
    public string? GroupTailTemplate { get; set; }
}
