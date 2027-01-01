using Cadmus.Core;
using Fusi.Tools.Configuration;
using Fusi.Tools.Data;
using Fusi.Tools.Text;
using Microsoft.Extensions.Logging;
using Proteus.Rendering;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Cadmus.Export;

/// <summary>
/// File-based plain text item composer. This is essentially used to export
/// plain text documents from a text item into a single file, or one file
/// per items group.
/// <para>Tag: <c>it.vedph.item-composer.txt.fs</c>.</para>
/// </summary>
[Tag("it.vedph.item-composer.txt.fs")]
public sealed class FSPlainTextItemComposer : ItemComposer, IItemComposer,
    IConfigurable<FSPlainTextItemComposerOptions>
{
    private FSPlainTextItemComposerOptions? _options;
    private string? _fileName;
    private Dictionary<string, object> _lastItemData = [];

    // ignore case, because the file system might ignore it
    private readonly HashSet<string> _usedFileNames =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Configures the object with the specified options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <exception cref="ArgumentNullException">options</exception>
    public void Configure(FSPlainTextItemComposerOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>
    /// Open the composer.
    /// </summary>
    /// <param name="output">The output object to use, or null to create
    /// a new one.</param>
    public override void Open(ItemComposition? output = null)
    {
        _fileName = null;
        _lastItemData = [];
        _usedFileNames.Clear();
        base.Open(output);
    }

    /// <summary>
    /// Gets the name of the file to start with the specified item. This is
    /// never equal to that of another file of the same session, which would
    /// be overwritten.
    /// </summary>
    /// <param name="item">The first item to write in the file.</param>
    /// <returns>Name without extension.</returns>
    private string GetFileName(IItem item)
    {
        string name = _options!.ItemGrouping &&
            !string.IsNullOrEmpty(item.GroupId)
            ? SanitizeFileName(item.GroupId, "_")
            : SanitizeFileName(item.Title);
        if (string.IsNullOrWhiteSpace(name)) name = SanitizeFileName(item.Id);

        string unique = name;
        int n = 1;
        while (!_usedFileNames.Add(unique)) unique = $"{name}_{++n}";

        if (n > 1)
        {
            Logger?.LogWarning("File {FileName} already written: using " +
                "{UniqueFileName} for group {GroupId}. Are items sorted by " +
                "group?", name, unique, item.GroupId);
        }
        return unique;
    }

    /// <summary>
    /// Writes the tails to the current file, if any. Their placeholders
    /// refer to the last item in the file.
    /// </summary>
    private void WriteTails()
    {
        if (_fileName == null) return;
        CloseGroup(_fileName);

        // nothing to end if no item was written
        if (Output?.Writers.ContainsKey(_fileName) != true ||
            string.IsNullOrEmpty(_options!.TextTail))
        {
            return;
        }
        WriteOutput(_fileName,
            TextTemplate.FillTemplate(_options.TextTail, _lastItemData));
    }

    /// <summary>
    /// Ensures the writer with the specified key exists in
    /// <see cref="ItemComposer.Output" />, creating it if required.
    /// </summary>
    /// <param name="key">The writer's key.</param>
    /// <exception cref="ArgumentNullException">key</exception>
    protected override void EnsureWriter(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (Output?.Writers.ContainsKey(key) != false) return;

        if (!string.IsNullOrEmpty(_options!.OutputDirectory) &&
            !Directory.Exists(_options.OutputDirectory))
        {
            Directory.CreateDirectory(_options.OutputDirectory ?? "");
        }
        Output.Writers[key] = new StreamWriter(
            Path.Combine(_options!.OutputDirectory ?? "", key + ".txt"),
            false,
            Encoding.UTF8);

        WriteOutput(key, FillTemplate(_options.TextHead));
    }

    /// <summary>
    /// Invoked when the item's group changed since the last call to
    /// <see cref="ItemComposer.Compose" />. This can be used when processing
    /// grouped items in order.
    /// </summary>
    /// <param name="item">The new item.</param>
    /// <param name="prevGroupId">The previous group identifier.</param>
    protected override void OnGroupChanged(IItem item, string? prevGroupId)
    {
        // ignore if not grouping items
        if (_options?.ItemGrouping != true) return;

        // close previous writer if any: the next item will start a new file
        if (_fileName != null)
        {
            WriteTails();
            Output?.FlushWriters(true);
        }
        _fileName = null;
    }

    /// <summary>
    /// Does the composition for the specified item.
    /// </summary>
    protected override void DoCompose()
    {
        if (Output == null || Context.Source == null) return;

        // first time we must build the filename
        IItem item = (IItem)Context.Source!;
        _fileName ??= GetFileName(item);
        _lastItemData = new Dictionary<string, object>(Context.Data);

        // item head if any
        if (!string.IsNullOrEmpty(_options!.ItemHead))
            WriteOutput(_fileName, FillTemplate(_options.ItemHead));

        // text: there must be one
        IPart? textPart = item.Parts.Find(
            p => p.RoleId == PartBase.BASE_TEXT_ROLE_ID);
        if (textPart == null || TextPartFlattener == null ||
            TextTreeRenderer == null)
        {
            return;
        }

        TreeNode<ExportedSegment>? tree = BuildTextTree(item);
        if (tree == null) return;

        // render blocks
        string? result = TextTreeRenderer.Render(tree, Context);
        if (result != null) WriteOutput(_fileName, result);

        // item tail if any
        if (!string.IsNullOrEmpty(_options!.ItemTail))
            WriteOutput(_fileName, FillTemplate(_options.ItemTail));
    }

    /// <summary>
    /// Close the composer.
    /// </summary>
    public override void Close()
    {
        WriteTails();
        base.Close();
    }
}

/// <summary>
/// Options for <see cref="FSPlainTextItemComposer"/>.
/// </summary>
public class FSPlainTextItemComposerOptions
{
    /// <summary>
    /// Gets or sets the optional text to write before each item. Its value
    /// can include placeholders in curly braces, corresponding to any of
    /// the metadata keys defined in the item composer's context.
    /// </summary>
    public string? ItemHead { get; set; }

    /// <summary>
    /// Gets or sets the optional text to write after each item. Its value
    /// can include placeholders in curly braces, corresponding to any of
    /// the metadata keys defined in the item composer's context.
    /// </summary>
    public string? ItemTail { get; set; }

    /// <summary>
    /// Gets or sets the optional text head. This is written at the start
    /// of the text flow. Its value can include placeholders in curly
    /// braces, corresponding to any of the metadata keys defined in
    /// the item composer's context.
    /// </summary>
    public string? TextHead { get; set; }

    /// <summary>
    /// Gets or sets the optional text tail. This is written at the end
    /// of each file. Its value can include placeholders in curly
    /// braces, corresponding to any of the metadata keys defined in
    /// the item composer's context for the last item of the file.
    /// </summary>
    public string? TextTail { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether item grouping is enabled.
    /// When enabled, whenever the group ID of the processed item changes
    /// in relation with the group ID of the latest processed item, a new
    /// file is created.
    /// </summary>
    public bool ItemGrouping { get; set; }

    /// <summary>
    /// Gets or sets the output directory.
    /// </summary>
    public string OutputDirectory { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="FSPlainTextItemComposerOptions"/>
    /// class.
    /// </summary>
    public FSPlainTextItemComposerOptions()
    {
        OutputDirectory = Environment.GetFolderPath(
            Environment.SpecialFolder.DesktopDirectory);
    }
}
