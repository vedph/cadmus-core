using Fusi.Tools.Text;
using System;
using System.Collections.Generic;

namespace Proteus.Rendering.Renderers;

/// <summary>
/// A text tree renderer which can wrap each group of items in a head and a
/// tail. The head is rendered before the first rendered item of the group,
/// and the tail after the last one. So, groups without any rendered item have
/// neither of them.
/// </summary>
/// <seealso cref="TextTreeRenderer{HandledType}" />
public abstract class GroupTextTreeRenderer<HandledType> :
    TextTreeRenderer<HandledType>
{
    /// <summary>
    /// Gets or sets the group ordinal. This is incremented each time a
    /// group changes.
    /// </summary>
    protected int GroupOrdinal { get; private set; }

    // the data of the last item rendered in the open group, or null if no
    // group is open. These are used for the tail, because when it gets
    // rendered the context already belongs to another item
    private Dictionary<string, object>? _groupData;
    private string _pendingTail = "";

    /// <summary>
    /// Gets or sets the pending group ID. This is set when a group changes,
    /// and cleared once its head has been rendered.
    /// </summary>
    protected string? PendingGroupId { get; private set; }

    /// <summary>
    /// Gets or sets the group head template. This must be set by the derived
    /// class from its options or logic.
    /// </summary>
    protected string? GroupHeadTemplate { get; set; }

    /// <summary>
    /// Gets or sets the group tail template. This must be set by the derived
    /// class from its options or logic.
    /// </summary>
    protected string? GroupTailTemplate { get; set; }

    /// <summary>
    /// Resets the state of this renderer. This is called once before
    /// starting the rendering process.
    /// </summary>
    /// <param name="context">The context.</param>
    public override void Reset(IRendererContext context)
    {
        GroupOrdinal = 0;
        PendingGroupId = null;
        _groupData = null;
        _pendingTail = "";
    }

    /// <summary>
    /// Gets the group identifier from the specified context.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <returns>Group ID or null.</returns>
    protected abstract string? GetGroupId(IRendererContext context);

    /// <summary>
    /// Called when items group has changed.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="prevGroupId">The previous group identifier.</param>
    public override void OnGroupChanged(IRendererContext context,
        string? prevGroupId)
    {
        CloseGroup();
        GroupOrdinal++;
        PendingGroupId = GetGroupId(context);
        if (string.IsNullOrEmpty(PendingGroupId)) PendingGroupId = null;
    }

    private void CloseGroup()
    {
        if (_groupData == null) return;

        if (!string.IsNullOrEmpty(GroupTailTemplate))
        {
            _pendingTail += TextTemplate.FillTemplate(
                GroupTailTemplate, _groupData);
        }
        _groupData = null;
    }

    /// <summary>
    /// Closes the current group if any, and gets the tail still to be
    /// rendered.
    /// </summary>
    /// <returns>Tail or empty string.</returns>
    protected string GetGroupTail()
    {
        CloseGroup();
        string tail = _pendingTail;
        _pendingTail = "";
        return tail;
    }

    /// <summary>
    /// Prepends to the received XML the tail of the previous group and the
    /// head of the new one, if they are still to be rendered.
    /// </summary>
    /// <param name="xml">The XML.</param>
    /// <param name="context">The renderer context.</param>
    /// <returns>Wrapped XML or just the input XML.</returns>
    protected string WrapXml(string xml, IRendererContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string prefix = _pendingTail;
        _pendingTail = "";

        bool isOpen = _groupData != null;
        if (PendingGroupId != null)
        {
            if (!string.IsNullOrEmpty(GroupHeadTemplate))
            {
                prefix += TextTemplate.FillTemplate(
                    GroupHeadTemplate, context.Data);
            }
            PendingGroupId = null;
            isOpen = true;
        }
        if (isOpen) _groupData = new Dictionary<string, object>(context.Data);

        return prefix + xml;
    }
}
