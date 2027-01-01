using Cadmus.Core;
using Cadmus.Core.Config;
using Cadmus.Core.Storage;
using Cadmus.Export.Config;
using Cadmus.Export.Filters;
using Cadmus.Export.ML;
using Cadmus.Export.ML.Renderers;
using Cadmus.Export.Renderers;
using Cadmus.General.Parts;
using Fusi.Tools;
using Fusi.Tools.Configuration;
using Fusi.Tools.Data;
using Proteus.Core.Text;
using Proteus.Rendering;
using Proteus.Rendering.Filters;
using Proteus.Rendering.Renderers;
using Proteus.Text.Filters;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using Xunit;

namespace Cadmus.Export.Test;

/// <summary>
/// Tests for the factory got from the default provider, i.e. without adding
/// any assembly other than that with TEI components, like the CLI tool does.
/// </summary>
public sealed class CadmusRenderingFactoryTest
{
    private static CadmusRenderingFactory GetFactory(string config) =>
        new StandardRenderingFactoryProvider().GetFactory(
            config, typeof(FSTeiOffItemComposer).Assembly);

    /// <summary>
    /// Gets a configuration with a composer having the specified options.
    /// </summary>
    private static string GetConfig(string composerOptions) => "{" + """
          "TextFilters": [
            { "Keys": "rep", "Id": "text-filter.str.replacer" },
            { "Keys": "md", "Id": "it.vedph.text-filter.str.markdown" },
            { "Keys": "off", "Id": "it.vedph.text-filter.str.markdown",
              "IsDisabled": true },
            { "Keys": "bad", "Id": "unknown-filter" }
          ],
          "TextTreeFilters": [
            { "Keys": "block",
              "Id": "it.vedph.text-tree-filter.block-linear" },
            { "Keys": "merge",
              "Id": "it.vedph.text-tree-filter.merge-linear" },
            { "Keys": "off", "Id": "it.vedph.text-tree-filter.merge-linear",
              "IsDisabled": true },
            { "Keys": "bad", "Id": "unknown-tree-filter" },
            { "Keys": "no-id" }
          ],
          "ContextSuppliers": [
            { "Keys": "flag", "Id": "it.vedph.renderer-context-supplier.flag" },
            { "Keys": "bad", "Id": "unknown-supplier" }
          ],
          "TextPartFlatteners": [
            { "Keys": "token", "Id": "it.vedph.text-flattener.token" },
            { "Keys": "bad", "Id": "unknown-flattener" }
          ],
          "TextTreeRenderers": [
            { "Keys": "tei",
              "Id": "it.vedph.text-tree-renderer.tei-off-linear",
              "Options": { "FilterKeys": [ "rep" ],
                "BlockElements": { "default": "tei:p" } } },
            { "Keys": "bad", "Id": "unknown-renderer" },
            { "Keys": "bad-ref",
              "Id": "it.vedph.text-tree-renderer.tei-off-linear",
              "Options": { "FilterKeys": [ "missing" ] } }
          ],
          "JsonRenderers": [
            { "Keys": "json", "Id": "it.vedph.json-renderer.null",
              "Options": { "FilterKeys": [ "rep", "off", "md" ] } },
            { "Keys": "bad", "Id": "unknown-json-renderer" },
            { "Keys": "bad-filter", "Id": "it.vedph.json-renderer.null",
              "Options": { "FilterKeys": [ "bad" ] } },
            { "Keys": "bad-ref", "Id": "it.vedph.json-renderer.null",
              "Options": { "FilterKeys": [ "rep", "missing" ] } }
          ],
          "ItemComposers": [
            { "Keys": "default",
              "Id": "it.vedph.item-composer.tei-standoff.fs",
              "Options": {
        """ + composerOptions + """
              } },
            { "Keys": "bad", "Id": "unknown-composer" },
            { "Keys": "bare", "Id": "it.vedph.item-composer.tei-standoff.fs" }
          ]
        }
        """;

    #region Default components
    public static TheoryData<string> GetProteusFilterIds() =>
    [
        .. new[] { typeof(ReplacerFilter).Assembly,
            typeof(Proteus.Text.Xml.XslTransformFilter).Assembly }
        .SelectMany(a => a.GetExportedTypes())
        .Where(t => !t.IsAbstract && typeof(ITextFilter).IsAssignableFrom(t))
        .Select(t => ComponentFactory.GetComponentTag(t))
        .OfType<string>()
    ];

    [Theory]
    [MemberData(nameof(GetProteusFilterIds))]
    public void GetTextFilters_Proteus_Found(string id)
    {
        CadmusRenderingFactory factory = GetFactory(
            $"{{\"TextFilters\":[{{\"Keys\":\"k\",\"Id\":\"{id}\"}}]}}");

        ITextFilter filter = Assert.Single(factory.GetTextFilters(["k"]));
        Assert.Equal(id, ComponentFactory.GetComponentTag(filter.GetType()));
    }

    [Theory]
    [InlineData("it.vedph.text-tree-filter.block-linear",
        typeof(BlockLinearTextTreeFilter))]
    [InlineData("it.vedph.text-tree-filter.merge-linear",
        typeof(MergeLinearTextTreeFilter))]
    [InlineData("it.vedph.text-tree-filter.app-parallel",
        typeof(AppParallelTextTreeFilter))]
    public void GetTextTreeFilter_Default_Found(string id, Type type)
    {
        CadmusRenderingFactory factory = GetFactory("{\"TextTreeFilters\":" +
            $"[{{\"Keys\":\"k\",\"Id\":\"{id}\"}}]}}");
        Assert.IsType(type, factory.GetTextTreeFilter("k"));
    }

    [Fact]
    public void GetFactory_NullProfile_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new StandardRenderingFactoryProvider().GetFactory(null!));
    }

    [Fact]
    public void ConfigureServices_AssemblyAddedTwice_RegisteredOnce()
    {
        // existing custom providers explicitly add these assemblies
        CadmusRenderingFactory factory = new StandardRenderingFactoryProvider()
            .GetFactory("{}",
                typeof(BlockLinearTextTreeFilter).Assembly,
                typeof(ReplacerFilter).Assembly,
                typeof(CadmusRenderingFactory).Assembly);

        foreach (Type type in new[] { typeof(ITextFilter),
            typeof(ITextTreeFilter), typeof(IJsonRenderer) })
        {
            object?[] services = [.. (IEnumerable<object?>)factory.Host.Services.GetService(
                typeof(IEnumerable<>)
                .MakeGenericType(type))!];
            Assert.NotEmpty(services);
            Assert.Equal(services.Length, services.Select(s => s!.GetType())
                .Distinct().Count());
        }
    }

    [Tag("text-filter.str.replacer")]
    public sealed class MyReplacerFilter : TextFilter<string>
    {
        protected override Task<object?> DoApplyAsync(string? text,
            IHasDataDictionary? context = null) =>
            Task.FromResult<object?>(text);
    }

    [Fact]
    public void GetTextFilters_SameIdInAddedAssembly_Wins()
    {
        CadmusRenderingFactory factory = new StandardRenderingFactoryProvider()
            .GetFactory(GetConfig(""), Assembly.GetExecutingAssembly());
        Assert.IsType<MyReplacerFilter>(
            Assert.Single(factory.GetTextFilters(["rep"])));
    }

    [Fact]
    public void Compose_BlockFilter_SplitsLines()
    {
        string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        try
        {
            CadmusRenderingFactory factory = GetFactory(GetConfig(
                $"\"OutputDirectory\": {JsonSerializer.Serialize(dir)}," + """
                "TextPartFlattenerKey": "token",
                "TextTreeFilterKeys": [ "block" ],
                "TextTreeRendererKey": "tei"
                """));

            Item item = new()
            {
                Title = "test", Description = "test", FacetId = "text",
                CreatorId = "zeus", UserId = "zeus", SortKey = "test"
            };
            TokenTextPart part = new()
            {
                ItemId = item.Id, CreatorId = "zeus", UserId = "zeus",
                RoleId = PartBase.BASE_TEXT_ROLE_ID, Citation = "1"
            };
            part.Lines.Add(new TextLine { Y = 1, Text = "que bixit" });
            part.Lines.Add(new TextLine { Y = 2, Text = "annos XX" });
            item.Parts.Add(part);

            IItemComposer composer = factory.GetComposer("default")!;
            composer.Open();
            composer.Compose(item);
            composer.Close();

            string xml = string.Concat(Directory.GetFiles(dir, "*",
                SearchOption.AllDirectories).Select(File.ReadAllText));
            XElement root = XElement.Parse("<r xmlns:tei='http://www.tei-c" +
                $".org/ns/1.0'>{xml}</r>");
            Assert.Equal(["que bixit", "annos XX"], root.Descendants()
                .Where(e => e.Name.LocalName == "p" &&
                    e.Parent!.Name.LocalName == "body")
                .Select(e => e.Value.Trim()));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
    #endregion

    #region References
    [Fact]
    public void GetComposer_AllReferences_Ok()
    {
        IItemComposer composer = GetFactory(GetConfig("""
            "ContextSupplierKeys": [ "flag" ],
            "TextPartFlattenerKey": "token",
            "TextTreeFilterKeys": [ "merge", "block" ],
            "TextTreeRendererKey": "tei",
            "JsonRendererKeys": [ "json" ]
            """)).GetComposer("default")!;

        Assert.Single(composer.ContextSuppliers);
        Assert.IsType<TokenTextPartFlattener>(composer.TextPartFlattener);
        // tree filters have the order of their keys
        Assert.Equal(
            [typeof(MergeLinearTextTreeFilter),
             typeof(BlockLinearTextTreeFilter)],
            composer.TextTreeFilters.Select(f => f.GetType()));
        Assert.IsType<TeiOffLinearTextTreeRenderer>(composer.TextTreeRenderer);
        Assert.Single(composer.TextTreeRenderer.Filters);
        Assert.IsType<NullJsonRenderer>(composer.JsonRenderers["json"]);
    }

    [Theory]
    // the key is not defined
    [InlineData("\"ContextSupplierKeys\": [ \"missing\" ]", "missing")]
    [InlineData("\"TextPartFlattenerKey\": \"missing\"", "missing")]
    [InlineData("\"TextTreeFilterKeys\": [ \"block\", \"missing\" ]",
        "missing")]
    [InlineData("\"TextTreeRendererKey\": \"missing\"", "missing")]
    [InlineData("\"JsonRendererKeys\": [ \"missing\" ]", "missing")]
    // the key is defined, but its component does not exist
    [InlineData("\"ContextSupplierKeys\": [ \"bad\" ]", "unknown-supplier")]
    [InlineData("\"TextPartFlattenerKey\": \"bad\"", "unknown-flattener")]
    [InlineData("\"TextTreeFilterKeys\": [ \"bad\" ]", "unknown-tree-filter")]
    [InlineData("\"TextTreeFilterKeys\": [ \"no-id\" ]", "no-id")]
    [InlineData("\"TextTreeRendererKey\": \"bad\"", "unknown-renderer")]
    [InlineData("\"JsonRendererKeys\": [ \"bad\" ]", "unknown-json-renderer")]
    // a referenced component has a wrong reference
    [InlineData("\"TextTreeRendererKey\": \"bad-ref\"", "missing")]
    [InlineData("\"JsonRendererKeys\": [ \"bad-ref\" ]", "missing")]
    [InlineData("\"JsonRendererKeys\": [ \"bad-filter\" ]", "unknown-filter")]
    public void GetComposer_WrongReference_Throws(string options, string name)
    {
        CadmusRenderingFactory factory = GetFactory(GetConfig(options));

        ComponentFactoryException ex = Assert.Throws<ComponentFactoryException>(
            () => factory.GetComposer("default"));
        Assert.Contains(name, ex.Message);
    }

    /// <summary>
    /// A repository having only a thesaurus.
    /// </summary>
    public class ThesaurusRepositoryProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod,
            object?[]? args)
        {
            if (targetMethod?.Name != "GetThesaurus")
                throw new NotSupportedException(targetMethod?.Name);
            Thesaurus thesaurus = new("colors@en");
            thesaurus.AddEntry(new ThesaurusEntry("r", "red"));
            return thesaurus;
        }
    }

    [Theory]
    [InlineData(true, "a red b")]
    [InlineData(false, "a $colors@en:r b")]
    public void Compose_ThesaurusFilter_RequiresRepository(
        bool hasRepository, string expected)
    {
        string config = GetConfig("""
            "TextPartFlattenerKey": "token",
            "TextTreeFilterKeys": [ "block" ],
            "TextTreeRendererKey": "tei"
            """)
            .Replace("\"FilterKeys\": [ \"rep\" ],",
                "\"FilterKeys\": [ \"thes\" ],")
            .Replace("\"TextFilters\": [", """
                "TextFilters": [
                  { "Keys": "thes",
                    "Id": "it.vedph.text-filter.str.mongo-thesaurus" },
                """);
        IItemComposer composer = GetFactory(config).GetComposer("default")!;
        if (hasRepository)
        {
            composer.Context.Repository = DispatchProxy
                .Create<ICadmusRepository, ThesaurusRepositoryProxy>();
        }

        Item item = new();
        TokenTextPart part = new() { RoleId = PartBase.BASE_TEXT_ROLE_ID };
        part.Lines.Add(new TextLine { Y = 1, Text = "a $colors@en:r b" });
        item.Parts.Add(part);

        using StringWriter writer = new();
        ItemComposition output = new();
        output.Writers[PartBase.BASE_TEXT_ROLE_ID] = writer;
        composer.Open(output);
        composer.Compose(item);

        Assert.Contains($">{expected}</", writer.ToString());
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("\"LayerKeys\": null", null)]
    [InlineData("\"LayerKeys\": []", "")]
    [InlineData("\"LayerKeys\": \"fr.a\"", "fr.a")]
    [InlineData("\"LayerKeys\": [ \"fr.b:x\", \"t:fr.a\" ]", "fr.b:x t:fr.a")]
    public void GetComposer_LayerKeys_Ok(string options, string? expected)
    {
        IItemComposer composer = GetFactory(GetConfig(options))
            .GetComposer("default")!;
        Assert.Equal(expected, composer.LayerKeys == null
            ? null : string.Join(" ", composer.LayerKeys.Order()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("it.vedph.token-text-layer")]
    [InlineData("it.vedph.comment")]
    public void GetComposer_InvalidLayerKey_Throws(string key)
    {
        CadmusRenderingFactory factory = GetFactory(GetConfig(
            $"\"LayerKeys\": [ \"fr.a\", \"{key}\" ]"));

        ComponentFactoryException ex = Assert.Throws<ComponentFactoryException>(
            () => factory.GetComposer("default"));
        Assert.Contains($"\"{key}\"", ex.Message);
    }

    [Fact]
    public void GetComposer_DisabledReference_Ignored()
    {
        IItemComposer composer = GetFactory(GetConfig(
            "\"TextTreeFilterKeys\": [ \"off\", \"block\" ]"))
            .GetComposer("default")!;
        Assert.IsType<BlockLinearTextTreeFilter>(
            Assert.Single(composer.TextTreeFilters));
    }

    [Theory]
    [InlineData("rep,md", typeof(ReplacerFilter), typeof(MarkdownTextFilter))]
    [InlineData("md,rep", typeof(MarkdownTextFilter), typeof(ReplacerFilter))]
    [InlineData("md,off,missing,rep,md",
        typeof(MarkdownTextFilter), typeof(ReplacerFilter))]
    public void GetTextFilters_OrderOfKeys(string keys, params Type[] expected)
    {
        Assert.Equal(expected, GetFactory(GetConfig(""))
            .GetTextFilters(keys.Split(',')).Select(f => f.GetType()));
    }

    [Theory]
    [InlineData("JsonRenderers", "it.vedph.json-renderer.null")]
    [InlineData("TextTreeRenderers",
        "it.vedph.text-tree-renderer.tei-off-linear")]
    public void GetRenderer_Filters_OrderOfKeys(string section, string id)
    {
        CadmusRenderingFactory factory = GetFactory($$"""
            {
              "TextFilters": [
                { "Keys": "a a2", "Id": "text-filter.str.replacer" },
                { "Keys": "b", "Id": "it.vedph.text-filter.str.markdown" }
              ],
              "{{section}}": [
                { "Keys": "k", "Id": "{{id}}",
                  "Options": { "FilterKeys": [ "b", "a2", "a" ] } }
              ]
            }
            """);
        IEnumerable<ITextFilter> filters = section == "JsonRenderers"
            ? factory.GetJsonRenderer("k")!.Filters
            : factory.GetTextTreeRenderer("k")!.Filters;
        // a filter with more keys is included once
        Assert.Equal([typeof(MarkdownTextFilter), typeof(ReplacerFilter)],
            filters.Select(f => f.GetType()));
    }

    [Fact]
    public void GetJsonRenderer_DisabledFilter_Ignored()
    {
        IJsonRenderer renderer = GetFactory(GetConfig(""))
            .GetJsonRenderer("json")!;
        Assert.Equal([typeof(ReplacerFilter), typeof(MarkdownTextFilter)],
            renderer.Filters.Select(f => f.GetType()));
    }

    [Fact]
    public void Get_UnknownId_Throws()
    {
        CadmusRenderingFactory factory = GetFactory(GetConfig(""));
        foreach (Action action in new Action[]
        {
            () => factory.GetComposer("bad"),
            () => factory.GetJsonRenderer("bad"),
            () => factory.GetTextTreeRenderer("bad"),
            () => factory.GetTextTreeFilter("bad"),
            () => factory.GetTextPartFlattener("bad"),
            () => factory.GetRendererContextSupplier("bad")
        })
        {
            Assert.Throws<ComponentFactoryException>(action);
        }
    }

    [Fact]
    public void Get_UnknownKey_Null()
    {
        // previews rely on this to know that a part has no renderer
        CadmusRenderingFactory factory = GetFactory(GetConfig(""));
        Assert.Null(factory.GetComposer("missing"));
        Assert.Null(factory.GetJsonRenderer("missing"));
        Assert.Null(factory.GetTextTreeRenderer("missing"));
        Assert.Null(factory.GetTextTreeFilter("missing"));
        Assert.Null(factory.GetTextPartFlattener("missing"));
        Assert.Null(factory.GetRendererContextSupplier("missing"));
        Assert.Null(factory.GetItemIdCollector());
    }

    [Fact]
    public void GetComposer_NoOptions_Ok()
    {
        IItemComposer composer =
            GetFactory(GetConfig("")).GetComposer("bare")!;
        Assert.Empty(composer.TextTreeFilters);
        Assert.Null(composer.TextTreeRenderer);
    }

    #region Composite components
    /// <summary>
    /// Sample composite renderer, listing the output for each tree.
    /// </summary>
    [Tag("test.text-tree-renderer.composite")]
    public sealed class MyCompositeRenderer : CompositeTextTreeRenderer<string>,
        ICadmusTextTreeRenderer
    {
        public List<ITextFilter> Filters { get; } = [];

        protected override string ComposeResult(TreeNode<ExportedSegment> tree,
            IRendererContext context, string? result, string? target) =>
            $"{target}[{result}]";
    }

    /// <summary>
    /// Sample renderer, listing the text of each node.
    /// </summary>
    [Tag("test.text-tree-renderer.nodes")]
    public sealed class MyNodesRenderer : CadmusTextTreeRenderer
    {
        protected override string DoCadmusRender(TreeNode<ExportedSegment> tree,
            CadmusRendererContext context)
        {
            List<string> texts = [];
            tree.Traverse(n =>
            {
                if (n.Data?.Text != null) texts.Add(n.Data.Text);
                return true;
            });
            return string.Join("|", texts);
        }
    }

    private static CadmusRenderingFactory GetCompositeFactory() =>
        new StandardRenderingFactoryProvider().GetFactory("""
        {
          "TextFilters": [
            { "Keys": "rep", "Id": "text-filter.str.replacer" }
          ],
          "TextTreeFilters": [
            { "Keys": "block",
              "Id": "it.vedph.text-tree-filter.block-linear" },
            { "Keys": "off", "IsDisabled": true,
              "Id": "it.vedph.text-tree-filter.block-linear" },
            { "Keys": "ok", "Id": "it.vedph.text-tree-filter.composite",
              "Options": { "InnerKey": "block" } },
            { "Keys": "nested", "Id": "it.vedph.text-tree-filter.composite",
              "Options": { "InnerKey": "ok" } },
            { "Keys": "inner-off",
              "Id": "it.vedph.text-tree-filter.composite",
              "Options": { "InnerKey": "off" } },
            { "Keys": "bare", "Id": "it.vedph.text-tree-filter.composite" },
            { "Keys": "wrong", "Id": "it.vedph.text-tree-filter.composite",
              "Options": { "InnerKey": "missing" } },
            { "Keys": "many", "Id": "it.vedph.text-tree-filter.composite",
              "Options": { "InnerKey": [ "block", "ok" ] } },
            { "Keys": "self", "Id": "it.vedph.text-tree-filter.composite",
              "Options": { "InnerKey": "self" } },
            { "Keys": "loop1", "Id": "it.vedph.text-tree-filter.composite",
              "Options": { "InnerKey": "loop2" } },
            { "Keys": "loop2", "Id": "it.vedph.text-tree-filter.composite",
              "Options": { "InnerKey": "loop1" } }
          ],
          "TextTreeRenderers": [
            { "Keys": "nodes", "Id": "test.text-tree-renderer.nodes",
              "Options": { "FilterKeys": [ "rep" ] } },
            { "Keys": "ok", "Id": "test.text-tree-renderer.composite",
              "Options": { "InnerKey": "nodes" } },
            { "Keys": "bare", "Id": "test.text-tree-renderer.composite" },
            { "Keys": "self", "Id": "test.text-tree-renderer.composite",
              "Options": { "InnerKey": "self" } }
          ],
          "ItemComposers": [
            { "Keys": "default", "Id": "it.vedph.item-composer.txt.fs",
              "Options": { "TextTreeFilterKeys": [ "ok" ],
                "TextTreeRendererKey": "ok" } }
          ]
        }
        """, Assembly.GetExecutingAssembly());

    /// <summary>
    /// Gets a root with two trees, each with a text of two lines.
    /// </summary>
    private static TreeNode<ExportedSegment> GetMultiTree()
    {
        TreeNode<ExportedSegment> root = new();
        foreach (string text in new[] { "a\nb", "c\nd" })
        {
            TreeNode<ExportedSegment> sub = new();
            sub.AddChild(new TreeNode<ExportedSegment>(
                new ExportedSegment { Text = text }));
            root.AddChild(sub);
        }
        return root;
    }

    [Fact]
    public void GetTextTreeFilter_Composite_InnerAppliedToEachTree()
    {
        CompositeTextTreeFilter filter = Assert.IsType<CompositeTextTreeFilter>(
            GetCompositeFactory().GetTextTreeFilter("ok"));
        Assert.IsType<BlockLinearTextTreeFilter>(filter.Component);

        TreeNode<ExportedSegment> tree = filter.Apply(GetMultiTree());

        Assert.Equal(2, tree.Children.Count);
        Assert.Equal("a|b", new MyNodesRenderer().Render(tree.Children[0],
            new CadmusRendererContext()));
        Assert.Equal("c|d", new MyNodesRenderer().Render(tree.Children[1],
            new CadmusRendererContext()));
    }

    [Fact]
    public void GetTextTreeFilter_NestedComposite_Ok()
    {
        CompositeTextTreeFilter filter = Assert.IsType<CompositeTextTreeFilter>(
            GetCompositeFactory().GetTextTreeFilter("nested"));
        CompositeTextTreeFilter inner = Assert.IsType<CompositeTextTreeFilter>(
            filter.Component);
        Assert.IsType<BlockLinearTextTreeFilter>(inner.Component);
    }

    [Fact]
    public void GetTextTreeFilter_CompositeWithDisabledInner_NoEffect()
    {
        CompositeTextTreeFilter filter = Assert.IsType<CompositeTextTreeFilter>(
            GetCompositeFactory().GetTextTreeFilter("inner-off"));
        Assert.Null(filter.Component);
    }

    [Theory]
    [InlineData("bare", "InnerKey")]
    [InlineData("many", "InnerKey")]
    [InlineData("wrong", "missing")]
    [InlineData("self", "self > self")]
    [InlineData("loop1", "loop1 > loop2 > loop1")]
    public void GetTextTreeFilter_InvalidComposite_Throws(string key,
        string message)
    {
        ComponentFactoryException ex = Assert.Throws<ComponentFactoryException>(
            () => GetCompositeFactory().GetTextTreeFilter(key));
        Assert.Contains(message, ex.Message);
    }

    [Theory]
    [InlineData("bare", "InnerKey")]
    [InlineData("self", "self > self")]
    public void GetTextTreeRenderer_InvalidComposite_Throws(string key,
        string message)
    {
        ComponentFactoryException ex = Assert.Throws<ComponentFactoryException>(
            () => GetCompositeFactory().GetTextTreeRenderer(key));
        Assert.Contains(message, ex.Message);
    }

    [Fact]
    public void GetComposer_Composites_Ok()
    {
        IItemComposer composer =
            GetCompositeFactory().GetComposer("default")!;
        TreeNode<ExportedSegment> tree =
            Assert.Single(composer.TextTreeFilters).Apply(GetMultiTree());

        MyCompositeRenderer renderer = Assert.IsType<MyCompositeRenderer>(
            composer.TextTreeRenderer);
        // the inner renderer has its own filters
        Assert.Single(Assert.IsType<MyNodesRenderer>(
            renderer.Component).Filters);
        Assert.Equal("[a|b][c|d]", renderer.Render(tree,
            new CadmusRendererContext()));
    }
    #endregion

    [Fact]
    public void GetItemIdCollector_UnknownId_Throws()
    {
        CadmusRenderingFactory factory = GetFactory(
            "{\"ItemIdCollector\":{\"Id\":\"unknown\"}}");
        Assert.Throws<ComponentFactoryException>(
            () => factory.GetItemIdCollector());
    }
    #endregion
}
