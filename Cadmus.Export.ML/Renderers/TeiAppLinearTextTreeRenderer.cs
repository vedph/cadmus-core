using Fusi.Tools.Configuration;
using Proteus.Text.Xml;
using System.Collections.Generic;

namespace Cadmus.Export.ML.Renderers;

/// <summary>
/// TEI linear text tree with single apparatus layer renderer.
/// <para>Tag: <c>it.vedph.text-tree-renderer.tei-app-linear</c>.</para>
/// </summary>
/// <seealso cref="TeiAppTextTreeRenderer" />
[Tag("it.vedph.text-tree-renderer.tei-app-linear")]
public sealed class TeiAppLinearTextTreeRenderer : TeiAppTextTreeRenderer,
    IConfigurable<AppLinearTextTreeRendererOptions>
{
    /// <summary>
    /// Configures this renderer with the specified options.
    /// </summary>
    /// <param name="options">The options.</param>
    public void Configure(AppLinearTextTreeRendererOptions options) =>
        Options = options ?? new AppLinearTextTreeRendererOptions();
}

/// <summary>
/// Options for <see cref="TeiAppLinearTextTreeRenderer"/>.
/// </summary>
/// <seealso cref="XmlTextFilterOptions" />
public class AppLinearTextTreeRendererOptions : Proteus.Rendering.XmlTextTreeRendererOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether to omit item source in the
    /// output XML. Item source can be used either for diagnostic purposes
    /// or for resolving links in a filter. If you don't need them and you
    /// want a smaller XML you can set this to true.
    /// </summary>
    public bool NoItemSource { get; set; }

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
    /// Gets or sets the value for the type attribute to add to <c>rdg</c>
    /// elements for zero-variants, i.e. variants with no text meaning an
    /// omission. If the entry has a tag, this is then added as
    /// <c>subtype</c>, while in any other case it is the <c>type</c>.
    /// If null or empty, no attribute will be added for omissions.
    /// The default is null.
    /// </summary>
    public string? ZeroVariantType { get; set; }

    /// <summary>
    /// Gets or sets the separator between the text and an addition before or
    /// after it, as the reading of an addition includes both. The default is
    /// a space; set it to an empty string when additions are parts of words.
    /// </summary>
    public string? AdditionSeparator { get; set; } =
        ApparatusReading.DEFAULT_SEPARATOR;

    /// <summary>
    /// Gets or sets the replacements for the identifiers of witnesses, e.g.
    /// to treat O1 as O. If the replacement is empty, the witness is ignored.
    /// </summary>
    public IDictionary<string, string>? WitReplacements { get; set; }

    /// <summary>
    /// Gets or sets the replacements for the identifiers of authors. If the
    /// replacement is empty, the author is ignored.
    /// </summary>
    public IDictionary<string, string>? AuthReplacements { get; set; }
}
