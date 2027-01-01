using Cadmus.General.Parts;
using Cadmus.Philology.Parts;
using Fusi.Tools.Configuration;
using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Proteus.Core.Text;
using Fusi.Tools.Data;
using Cadmus.Core;
using Proteus.Rendering;

namespace Cadmus.Export.ML.Renderers;

/// <summary>
/// JSON renderer for standoff TEI apparatus layer part. This works in tandem
/// with <see cref="TeiOffLinearTextTreeRenderer"/>, whose task is building the
/// base text referenced by the apparatus entries. Its output is a
/// <c>listApp</c> with an <c>app</c> for each fragment, whose <c>from</c> and
/// <c>to</c> attributes point to the text (double end-point method).
/// <para>Tag: <c>it.vedph.json-renderer.tei-off.apparatus</c>.</para>
/// </summary>
/// <seealso cref="Export.Renderers.CadmusJsonRenderer" />
/// <seealso cref="IJsonRenderer" />
[Tag("it.vedph.json-renderer.tei-off.apparatus")]
public sealed class TeiOffApparatusJsonRenderer : MLJsonRenderer,
    IJsonRenderer, IConfigurable<TeiOffApparatusJsonRendererOptions>
{
    private readonly JsonSerializerOptions _jsonOptions;
    private TeiAppHelper _tei;

    private TeiOffApparatusJsonRendererOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="TeiOffApparatusJsonRenderer"/>
    /// class.
    /// </summary>
    public TeiOffApparatusJsonRenderer()
    {
        _jsonOptions = new()
        {
            AllowTrailingCommas = true,
            PropertyNameCaseInsensitive = true,
        };
        _options = new();
        _tei = TeiAppHelper.Create(_options);
    }

    /// <summary>
    /// Configures the object with the specified options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <exception cref="ArgumentNullException">options</exception>
    public void Configure(TeiOffApparatusJsonRendererOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _tei = TeiAppHelper.Create(_options);
    }

    /// <summary>
    /// Renders the specified JSON code.
    /// </summary>
    /// <param name="json">The input JSON.</param>
    /// <param name="context">The optional renderer context.</param>
    /// <param name="tree">The optional text tree. This is used for layer
    /// fragments to get source IDs targeting the various portions of the
    /// text.</param>
    /// <returns>Rendered output.</returns>
    /// <exception cref="InvalidOperationException">null tree</exception>
    protected override string DoRender(string json,
        CadmusRendererContext context, TreeNode<ExportedSegment>? tree = null)
    {
        if (tree == null)
        {
            throw new InvalidOperationException("Text tree is required " +
                "for rendering standoff apparatus");
        }

        // configure the helper
        _tei.Configure(context, tree);

        // read fragments array
        JsonNode? root = JsonNode.Parse(json);
        ApparatusLayerFragment[]? fragments =
            root?["fragments"].Deserialize<ApparatusLayerFragment[]>(_jsonOptions);
        if (fragments == null) return "";

        // get the prefix of fragment IDs from the part
        TokenTextLayerPart<ApparatusLayerFragment> defaultPart = new();
        string typeId = root!["typeId"]?.GetValue<string>()
            ?? defaultPart.TypeId;
        string roleId = root["roleId"]?.GetValue<string>()
            ?? defaultPart.RoleId!;
        string prefix = $"{typeId}:{roleId}@";
        IItem? item = context.Source as IItem;
        string partId = root["id"]?.GetValue<string>()
            ?? $"{item?.Id}/{roleId}";

        // listApp @source="^ID"
        XElement list = new(_options.ResolvePrefixedName(_options.RootElement));
        if (!_options.NoItemSource && item != null)
        {
            list.SetAttributeValue("source",
                TeiItemComposer.ITEM_ID_PREFIX + item.Id);
        }

        // app for each fragment linked to the text
        FragmentLinkTable links = context.GetFragmentLinks(tree);
        for (int i = 0; i < fragments.Length; i++)
        {
            string fragmentId = prefix + i;
            XElement app = _tei.BuildAppElement(partId, fragments[i], i,
                links.GetText(fragmentId), _options.ZeroVariantType);

            if (AddTextPointers(fragmentId, app, links, context))
                list.Add(app);
        }
        if (!list.HasElements) return "";

        return list.ToString(_options.IsIndented
            ? SaveOptions.OmitDuplicateNamespaces
            : SaveOptions.DisableFormatting | SaveOptions.OmitDuplicateNamespaces);
    }
}

/// <summary>
/// Options for <see cref="TeiOffApparatusJsonRenderer"/>. These are the same
/// of the linear apparatus renderer, except for the default value of
/// <see cref="Proteus.Rendering.XmlTextTreeRendererOptions.RootElement"/>, which here is
/// <c>tei:listApp</c>.
/// </summary>
public class TeiOffApparatusJsonRendererOptions :
    AppLinearTextTreeRendererOptions
{
    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="TeiOffApparatusJsonRendererOptions"/> class.
    /// </summary>
    public TeiOffApparatusJsonRendererOptions()
    {
        RootElement = "tei:listApp";
    }
}
