using Cadmus.Core;
using Cadmus.Export.Renderers;
using Fusi.Tools.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Proteus.Core.Text;
using Proteus.Rendering;
using Proteus.Rendering.Filters;
using Proteus.Text.Filters;
using Proteus.Text.Xml;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Cadmus.Export.Config;

/// <summary>
/// Rendering components factory.
/// </summary>
/// <remarks>The JSON configuration has the following sections:
/// <list type="bullet">
/// <item>
/// <term><c>ContextSuppliers</c></term>
/// <description>List of renderer context suppliers, each named with a key,
/// and having its component ID and eventual options. The key is an arbitrary
/// string, used in the scope of the configuration to reference each filter from
/// other sections.</description>
/// </item>
/// <item>
/// <term><c>TextTreeFilters</c></term>
/// <description>List of text tree filters, each named with a key, and having
/// its component ID and eventual options. The key is an arbitrary string,
/// used in the scope of the configuration to reference each filter from
/// other sections. Composite filters have an <c>InnerKey</c> option with the
/// key of the filter they wrap.</description>
/// </item>
/// <item>
/// <term><c>TextFilters</c></term>
/// <description>List of text filters, each named with a key, and having
/// its component ID and eventual options. The key is an arbitrary string,
/// used in the scope of the configuration to reference each filter from
/// other sections.</description>
/// </item>
/// <item>
/// <term><c>JsonRenderers</c></term>
/// <description>List of JSON renderers, each named with a key, and having
/// its component ID and eventual options. The key corresponds to the part
/// type ID, eventually followed by <c>|</c> and its role ID in the case
/// of a layer part. This allows mapping each part type to a specific
/// renderer ID. This key is used in the scope of the configuration to
/// reference each filter from other sections. Under options, any renderer
/// can have a <c>FilterKeys</c> property which is an array of filter keys,
/// representing the filters used by that renderer, to be applied in the
/// specified order.</description>
/// </item>
/// <item>
/// <term><c>TextPartFlatteners</c></term>
/// <description>List of text part flatteners, each named with a key, and
/// having its component ID and eventual options. The key is an arbitrary
/// string, used in the scope of the configuration to reference each filter
/// from other sections.</description>
/// </item>
/// <item>
/// <term><c>TextTreeRenderers</c></term>
/// <description>List of text tree renderers, each named with a key, and
/// having its component ID and eventual options. The key is an arbitrary
/// string, used in the scope of the configuration to reference each filter
/// from other sections. Composite renderers have an <c>InnerKey</c> option
/// with the key of the renderer they wrap.</description>
/// </item>
/// <item>
/// <term><c>ItemComposers</c></term>
/// <description>List of item composers, each named with a key, and having
/// its component ID and eventual options. The key is an arbitrary string,
/// not used elsewhere in the context of the configuration. It is used as
/// an argument for UI which process data export. Each composer can have
/// among its options a <c>TextPartFlattenerKey</c>, a <c>TextTreeFilterKeys</c>,
/// a <c>TextBlockRendererKey</c> and a <c>JsonRendererKeys</c>, referencing
/// the corresponding components by their key. Also, <c>LayerKeys</c> can list
/// the role IDs of the layers to include in the output.</description>
/// </item>
/// <item>
/// <term><c>ItemIdCollector</c></term>
/// <description>A single item ID collector to use when required. It has
/// the component ID, and eventual options.</description>
/// </item>
/// </list>
/// <para>A component which cannot be found is an error
/// (<see cref="ComponentFactoryException"/>), both when its ID does not belong
/// to any of the registered assemblies, and when its key is referenced by
/// another component but it is not defined in the configuration. Instead,
/// requesting a component with a key which is not in the configuration just
/// returns null; and references to filters, suppliers, and flatteners which
/// were disabled (<c>IsDisabled</c>) are ignored.</para>
/// </remarks>
/// <remarks>
/// Initializes a new instance of the <see cref="CadmusRenderingFactory" />
/// class.
/// </remarks>
/// <param name="host">The host.</param>
public class CadmusRenderingFactory(IHost host) : ComponentFactory(host)
{
    /// <summary>
    /// The name of the connection string property to be supplied
    /// in POCO option objects (<c>ConnectionString</c>).
    /// </summary>
    public const string CONNECTION_STRING_NAME = "ConnectionString";

    /// <summary>
    /// The name of the option with the key of the inner component of a
    /// composite component (<see cref="IHasCompositeComponent{T}"/>).
    /// </summary>
    public const string INNER_KEY_NAME = "InnerKey";

    /// <summary>
    /// The optional general connection string to supply to any component
    /// requiring an option named <see cref="CONNECTION_STRING_NAME"/>
    /// (=<c>ConnectionString</c>), when this option is not specified
    /// in its configuration.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Overrides the options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="section">The section.</param>
    protected override void OverrideOptions(object options,
        IConfigurationSection? section)
    {
        Type optionType = options.GetType();

        // if we have a default connection AND the options type
        // has a ConnectionString property, see if we should supply a value
        // for it
        PropertyInfo? property;
        if (ConnectionString != null &&
            (property = optionType.GetProperty(CONNECTION_STRING_NAME)) != null)
        {
            // here we can safely discard the returned object as it will
            // be equal to the input options, which is not null
            SupplyProperty(optionType, property, options, ConnectionString);
        }
    }

    /// <summary>
    /// Configures the container services to use components from
    /// <c>Cadmus.Export</c>, <c>Proteus.Rendering</c>, <c>Proteus.Text</c>,
    /// <c>Proteus.Text.Xml</c>, and the additional assemblies if any.
    /// When more components have the same tag, those from <c>Cadmus.Export</c>
    /// come first, followed by those from the additional assemblies.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="additionalAssemblies">The optional additional
    /// assemblies.</param>
    /// <exception cref="ArgumentNullException">container</exception>
    public static void ConfigureServices(IServiceCollection services,
        params Assembly[] additionalAssemblies)
    {
        ArgumentNullException.ThrowIfNull(services);

        // https://simpleinjector.readthedocs.io/en/latest/advanced.html?highlight=batch#batch-registration
        Assembly[] assemblies =
        [
            // Cadmus.Export
            typeof(XsltJsonRenderer).Assembly
        ];
        if (additionalAssemblies?.Length > 0)
            assemblies = [.. assemblies, .. additionalAssemblies];

        // generic filters come last, so that they never replace a component
        // from the additional assemblies. An assembly might have been
        // explicitly added too, so ensure that it is used once
        assemblies = [.. assemblies.Concat(
        [
            // Proteus.Rendering
            typeof(BlockLinearTextTreeFilter).Assembly,
            // Proteus.Text
            typeof(ReplacerFilter).Assembly,
            // Proteus.Text.Xml
            typeof(XslTransformFilter).Assembly
        ]).Distinct()];

        // register the components for the specified interfaces
        // from all the assemblies
        foreach (Type it in new[]
        {
            typeof(ICadmusRendererContextSupplier),
            typeof(IJsonRenderer),
            typeof(ICadmusTextTreeRenderer),
            typeof(ITextPartFlattener),
            typeof(ITextTreeFilter),
            typeof(ITextFilter),
            typeof(IItemComposer),
            typeof(IItemIdCollector),
        })
        {
            foreach (Type t in GetAssemblyConcreteTypes(assemblies, it))
            {
                services.AddTransient(it, t);
            }
        }
    }

    private HashSet<string> CollectKeys(string collectionPath)
    {
        HashSet<string> keys = [];
        foreach (var entry in
            ComponentFactoryConfigEntry.ReadComponentEntries(
            Configuration, collectionPath)
            .Where(e => e.Keys?.Count > 0))
        {
            foreach (string id in entry.Keys!) keys.Add(id);
        }
        return keys;
    }

    /// <summary>
    /// Gets all the keys registered for JSON renderers in the
    /// configuration of this factory. This is used by client code
    /// to determine for which Cadmus objects a preview is available.
    /// </summary>
    /// <returns>List of unique keys.</returns>
    public HashSet<string> GetJsonRendererKeys()
        => CollectKeys("JsonRenderers");

    /// <summary>
    /// Gets all the keys registered for JSON text part flatteners
    /// in the configuration of this factory. This is used by client code
    /// to determine for which Cadmus objects a preview is available.
    /// </summary>
    /// <returns>List of unique keys.</returns>
    public HashSet<string> GetFlattenerKeys()
        => CollectKeys("TextPartFlatteners");

    /// <summary>
    /// Gets all the keys registered for item composers in the configuration
    /// of this factory.
    /// </summary>
    /// <returns>List of unique keys.</returns>
    public HashSet<string> GetComposerKeys()
        => CollectKeys("ItemComposers");

    private List<ComponentFactoryConfigEntry> GetEntries(
        string collectionPath, string key) =>
        [.. ComponentFactoryConfigEntry.ReadComponentEntries(
            Configuration, collectionPath)
            .Where(e => e.Keys?.Contains(key) == true)];

    /// <summary>
    /// Creates the component defined by the specified configuration entry.
    /// </summary>
    /// <typeparam name="T">The component's type.</typeparam>
    /// <param name="entry">The entry.</param>
    /// <param name="collectionPath">The path of the entry's section.</param>
    /// <param name="key">The entry's key.</param>
    /// <returns>Component.</returns>
    /// <exception cref="ComponentFactoryException">component not found
    /// </exception>
    private T CreateComponent<T>(ComponentFactoryConfigEntry entry,
        string collectionPath, string key) where T : class
    {
        if (string.IsNullOrEmpty(entry.Tag))
        {
            throw new ComponentFactoryException(
                $"No Id for the component with key \"{key}\" in " +
                $"{collectionPath}");
        }

        return GetComponent<T>(entry.Tag, entry.OptionsPath)
            ?? throw new ComponentFactoryException(
                $"Component \"{entry.Tag}\" with key \"{key}\" in " +
                $"{collectionPath} not found: check its Id, or add its " +
                "assembly to those used by the rendering factory");
    }

    /// <summary>
    /// Gets the first enabled component with the specified key.
    /// </summary>
    /// <typeparam name="T">The component's type.</typeparam>
    /// <param name="collectionPath">The path of the section.</param>
    /// <param name="key">The key.</param>
    /// <returns>Component, or null if the key is not in the configuration
    /// or its component is disabled.</returns>
    /// <exception cref="ComponentFactoryException">component not found
    /// </exception>
    private T? GetComponentByKey<T>(string collectionPath, string key)
        where T : class
    {
        ComponentFactoryConfigEntry? entry = GetEntries(collectionPath, key)
            .Find(e => !e.IsDisabled);
        return entry == null
            ? null : CreateComponent<T>(entry, collectionPath, key);
    }

    /// <summary>
    /// Gets the keys listed in the specified option, ensuring that each of
    /// them is defined in the section it refers to.
    /// </summary>
    /// <param name="optionsPath">The path to the options of the component
    /// with the references, or null if it has no options.</param>
    /// <param name="name">The option's name.</param>
    /// <param name="collectionPath">The path of the section the keys refer
    /// to.</param>
    /// <returns>Keys.</returns>
    /// <exception cref="ComponentFactoryException">key not defined</exception>
    private string[] GetReferences(string? optionsPath, string name,
        string collectionPath)
    {
        if (optionsPath == null) return [];

        string path = $"{optionsPath}:{name}";
        IConfigurationSection section = Configuration.GetSection(path);
        if (!section.Exists()) return [];

        // a single string is used for options with a single key
        string[] keys = string.IsNullOrEmpty(section.Value)
            ? section.Get<string[]>() ?? [] : [section.Value];

        foreach (string key in keys)
        {
            if (GetEntries(collectionPath, key).Count == 0)
            {
                throw new ComponentFactoryException(
                    $"Key \"{key}\" referenced by {path} not found in " +
                    collectionPath);
            }
        }
        return keys;
    }

    /// <summary>
    /// Sets the inner component of the received component, when it is a
    /// composite. The inner component can in turn be a composite.
    /// </summary>
    /// <typeparam name="T">The type of the inner component.</typeparam>
    /// <param name="component">The component.</param>
    /// <param name="entry">The component's entry.</param>
    /// <param name="collectionPath">The path of the section with both the
    /// component and its inner component.</param>
    /// <param name="outerKeys">The keys used to get to this component,
    /// including its own key.</param>
    /// <param name="getInner">The function used to get the inner component
    /// from its key and the keys used to get to it.</param>
    /// <exception cref="ComponentFactoryException">inner component not
    /// specified or not found, or including itself</exception>
    private void SetInnerComponent<T>(object component,
        ComponentFactoryConfigEntry entry, string collectionPath,
        string[] outerKeys, Func<string, string[], T?> getInner)
        where T : class
    {
        if (component is not IHasCompositeComponent<T> composite) return;

        string[] keys = GetReferences(entry.OptionsPath, INNER_KEY_NAME,
            collectionPath);
        if (keys.Length != 1)
        {
            // a component might provide its own default
            if (keys.Length == 0 && composite.Component != null) return;

            throw new ComponentFactoryException(
                $"Composite component \"{entry.Tag}\" with key " +
                $"\"{outerKeys[^1]}\" in {collectionPath} requires a single " +
                $"key in its option {INNER_KEY_NAME}");
        }

        if (outerKeys.Contains(keys[0]))
        {
            throw new ComponentFactoryException(
                $"Circular reference in {collectionPath}: " +
                string.Join(" > ", [.. outerKeys, keys[0]]));
        }
        composite.Component = getInner(keys[0], [.. outerKeys, keys[0]]);
    }

    /// <summary>
    /// Gets the keys of the layers selected by the options of a composer.
    /// </summary>
    /// <param name="optionsPath">The path to the options of the composer,
    /// or null if it has no options.</param>
    /// <returns>Keys, or null when there is no selection. An empty array
    /// selects no layer at all.</returns>
    /// <exception cref="ComponentFactoryException">invalid key</exception>
    private HashSet<string>? GetLayerKeys(string? optionsPath)
    {
        if (optionsPath == null) return null;

        string path = $"{optionsPath}:LayerKeys";
        IConfigurationSection section = Configuration.GetSection(path);

        HashSet<string> keys;
        if (section.GetChildren().Any())
            keys = [.. section.GetChildren().Select(c => c.Value ?? "")];
        else if (section.Value == null)
            return null;
        else
            keys = section.Value.Length == 0 ? [] : [section.Value];

        // a key is a role ID, optionally preceded by type ID and :
        string? invalid = keys.FirstOrDefault(k =>
            !k.StartsWith(PartBase.FR_PREFIX, StringComparison.Ordinal) &&
            !k.Contains(CadmusPreviewer.RENDERER_KEY_SEPARATOR +
                PartBase.FR_PREFIX, StringComparison.Ordinal));
        if (invalid != null)
        {
            throw new ComponentFactoryException(
                $"Invalid key \"{invalid}\" in {path}: expected the role ID " +
                $"of a layer, starting with \"{PartBase.FR_PREFIX}\", " +
                "optionally preceded by its type ID and a colon");
        }
        return keys;
    }

    /// <summary>
    /// Gets the renderer context supplier with the specified key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The supplier or null if not found.</returns>
    /// <exception cref="ComponentFactoryException">component not found, or
    /// referenced by a key which is not defined</exception>
    public ICadmusRendererContextSupplier? GetRendererContextSupplier(string key)
        => GetComponentByKey<ICadmusRendererContextSupplier>(
            "ContextSuppliers", key);

    /// <summary>
    /// Gets the JSON renderer with the specified key. The renderer can
    /// specify filters in its <c>Options:FilterKeys</c> array property.
    /// </summary>
    /// <param name="key">The key of the requested renderer.</param>
    /// <returns>Renderer or null if not found.</returns>
    /// <exception cref="ComponentFactoryException">component not found, or
    /// referenced by a key which is not defined</exception>
    public IJsonRenderer? GetJsonRenderer(string key)
    {
        ComponentFactoryConfigEntry? entry =
            GetEntries("JsonRenderers", key).FirstOrDefault();
        if (entry == null) return null;

        IJsonRenderer renderer = CreateComponent<IJsonRenderer>(
            entry, "JsonRenderers", key);

        // add filters if specified in Options:FilterKeys
        foreach (ITextFilter filter in GetTextFilters(GetReferences(
            entry.OptionsPath, "FilterKeys", "TextFilters")))
        {
            renderer.Filters.Add(filter);
        }

        return renderer;
    }

    /// <summary>
    /// Gets the text tree renderer with the specified key. A composite
    /// renderer (<see cref="IHasCompositeComponent{T}"/> of
    /// <see cref="ITextTreeRenderer{T}"/> of string) gets its inner renderer
    /// from the key in its <c>Options:InnerKey</c> property.
    /// </summary>
    /// <param name="key">The key of the requested renderer.</param>
    /// <returns>Renderer or null if not found.</returns>
    /// <exception cref="ComponentFactoryException">component not found, or
    /// referenced by a key which is not defined</exception>
    public ICadmusTextTreeRenderer? GetTextTreeRenderer(string key) =>
        GetTextTreeRenderer(key, [key]);

    private ICadmusTextTreeRenderer? GetTextTreeRenderer(string key,
        string[] keys)
    {
        ComponentFactoryConfigEntry? entry =
            GetEntries("TextTreeRenderers", key).FirstOrDefault();
        if (entry == null) return null;

        ICadmusTextTreeRenderer renderer =
            CreateComponent<ICadmusTextTreeRenderer>(
                entry, "TextTreeRenderers", key);

        SetInnerComponent<ITextTreeRenderer<string>>(renderer, entry,
            "TextTreeRenderers", keys, GetTextTreeRenderer);

        // add filters if specified in Options:FilterKeys
        renderer.Filters.AddRange(GetTextFilters(GetReferences(
            entry.OptionsPath, "FilterKeys", "TextFilters")));

        return renderer;
    }

    /// <summary>
    /// Gets the text part flattener with the specified key.
    /// </summary>
    /// <param name="key">The key of the requested flattener.</param>
    /// <returns>Flattener or null if not found.</returns>
    /// <exception cref="ComponentFactoryException">component not found, or
    /// referenced by a key which is not defined</exception>
    public ITextPartFlattener? GetTextPartFlattener(string key) =>
        GetComponentByKey<ITextPartFlattener>("TextPartFlatteners", key);

    /// <summary>
    /// Gets the text tree filter with the specified key. A composite filter
    /// (<see cref="IHasCompositeComponent{T}"/> of
    /// <see cref="ITextTreeFilter"/>) gets its inner filter from the key in
    /// its <c>Options:InnerKey</c> property. If the inner filter is disabled,
    /// the composite filter has no effect.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>Filter or null if not found.</returns>
    /// <exception cref="ComponentFactoryException">component not found, or
    /// referenced by a key which is not defined</exception>
    public ITextTreeFilter? GetTextTreeFilter(string key) =>
        GetTextTreeFilter(key, [key]);

    private ITextTreeFilter? GetTextTreeFilter(string key, string[] keys)
    {
        ComponentFactoryConfigEntry? entry = GetEntries("TextTreeFilters", key)
            .Find(e => !e.IsDisabled);
        if (entry == null) return null;

        ITextTreeFilter filter = CreateComponent<ITextTreeFilter>(
            entry, "TextTreeFilters", key);

        SetInnerComponent<ITextTreeFilter>(filter, entry, "TextTreeFilters",
            keys, GetTextTreeFilter);

        return filter;
    }

    /// <summary>
    /// Gets the text filters with the specified keys, in the order of these
    /// keys. Filters are listed under section <c>TextFilters</c>, each with
    /// one or more keys.
    /// Then, these keys are used to include post-rendition filters by
    /// listing one or more of them in the <c>FilterKeys</c> option,
    /// an array of strings.
    /// </summary>
    /// <param name="keys">The desired keys. Keys which are not in the
    /// configuration are ignored.</param>
    /// <returns>Filters. When more filters have the same key, they are in the
    /// order of the configuration; and a filter with more keys is included
    /// only once.</returns>
    /// <exception cref="ArgumentNullException">keys</exception>
    /// <exception cref="ComponentFactoryException">component not found
    /// </exception>
    public IList<ITextFilter> GetTextFilters(IList<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);

        List<ITextFilter> filters = [];
        HashSet<int> indexes = [];
        foreach (string key in keys)
        {
            foreach (ComponentFactoryConfigEntry entry in
                GetEntries("TextFilters", key)
                .Where(e => !e.IsDisabled && indexes.Add(e.Index)))
            {
                filters.Add(CreateComponent<ITextFilter>(
                    entry, "TextFilters", key));
            }
        }
        return filters;
    }

    /// <summary>
    /// Gets an item composer by key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>Composer or null if not found.</returns>
    /// <exception cref="ComponentFactoryException">component not found, or
    /// referenced by a key which is not defined</exception>
    /// <exception cref="ArgumentNullException">key</exception>
    public IItemComposer? GetComposer(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        // ItemComposers: match by key
        ComponentFactoryConfigEntry? entry =
            GetEntries("ItemComposers", key).FirstOrDefault();
        if (entry == null) return null;

        // instantiate composer
        IItemComposer composer = CreateComponent<IItemComposer>(
            entry, "ItemComposers", key);

        // add renderer context suppliers if specified in Options:ContextSupplierKeys
        foreach (string sKey in GetReferences(entry.OptionsPath,
            "ContextSupplierKeys", "ContextSuppliers"))
        {
            ICadmusRendererContextSupplier? supplier =
                GetRendererContextSupplier(sKey);
            if (supplier != null) composer.ContextSuppliers.Add(supplier);
        }

        // add text part flattener if specified in Options:TextPartFlattenerKey
        foreach (string cKey in GetReferences(entry.OptionsPath,
            "TextPartFlattenerKey", "TextPartFlatteners"))
        {
            composer.TextPartFlattener = GetTextPartFlattener(cKey);
        }

        // add text tree filters if specified in Options:TextTreeFilterKeys
        foreach (string cKey in GetReferences(entry.OptionsPath,
            "TextTreeFilterKeys", "TextTreeFilters"))
        {
            ITextTreeFilter? filter = GetTextTreeFilter(cKey);
            if (filter != null) composer.TextTreeFilters.Add(filter);
        }

        // add text tree renderer if specified in Options:TextTreeRendererKey
        foreach (string cKey in GetReferences(entry.OptionsPath,
            "TextTreeRendererKey", "TextTreeRenderers"))
        {
            composer.TextTreeRenderer = GetTextTreeRenderer(cKey);
        }

        // add renderers if specified in Options.JsonRendererKeys
        foreach (string cKey in GetReferences(entry.OptionsPath,
            "JsonRendererKeys", "JsonRenderers"))
        {
            IJsonRenderer? renderer = GetJsonRenderer(cKey);
            if (renderer != null) composer.JsonRenderers[cKey] = renderer;
        }

        // select layers if specified in Options:LayerKeys
        HashSet<string>? layerKeys = GetLayerKeys(entry.OptionsPath);
        if (layerKeys != null) composer.LayerKeys = layerKeys;

        return composer;
    }

    /// <summary>
    /// Gets the item identifiers collector if any.
    /// </summary>
    /// <returns>The collector defined in this factory configuration,
    /// or null.</returns>
    /// <exception cref="ComponentFactoryException">the collector is defined,
    /// but its component was not found</exception>
    public IItemIdCollector? GetItemIdCollector() =>
        Configuration.GetSection("ItemIdCollector").Exists()
            ? GetComponent<IItemIdCollector>("ItemIdCollector", true)
            : null;
}
