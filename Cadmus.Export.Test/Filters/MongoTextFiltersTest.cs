using Cadmus.Core;
using Cadmus.Core.Config;
using Cadmus.Core.Storage;
using Cadmus.Export.Filters;
using Cadmus.General.Parts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Cadmus.Export.Test.Filters;

/// <summary>
/// Tests for the text filters getting data from the repository. In the API,
/// the same filter is shared by all the concurrent preview requests.
/// </summary>
public sealed class MongoTextFiltersTest
{
    public class RepositoryProxy : DispatchProxy
    {
        private int _thesaurusCount;

        public int ThesaurusCount => _thesaurusCount;

        protected override object? Invoke(MethodInfo? targetMethod,
            object?[]? args)
        {
            switch (targetMethod?.Name)
            {
                case nameof(ICadmusRepository.GetThesaurus):
                    Interlocked.Increment(ref _thesaurusCount);
                    string id = (string)args![0]!;
                    if (id.StartsWith('x')) return null;
                    Thesaurus thesaurus = new(id);
                    thesaurus.AddEntry(new ThesaurusEntry("e", "value of " + id));
                    return thesaurus;

                case nameof(ICadmusRepository.GetItem):
                    return new Item { Id = (string)args![0]! };

                case nameof(ICadmusRepository.GetItemParts):
                    // the text is the ID of its item
                    string itemId = ((IEnumerable<string>)args![0]!).First();
                    TokenTextPart part = new() { ItemId = itemId };
                    part.Lines.Add(new TextLine { Y = 1, Text = itemId });
                    return new List<IPart> { part };

                default:
                    throw new NotSupportedException(targetMethod?.Name);
            }
        }
    }

    private static CadmusRendererContext GetContext(string? itemId = null)
    {
        CadmusRendererContext context = new()
        {
            Repository = DispatchProxy
                .Create<ICadmusRepository, RepositoryProxy>()
        };
        if (itemId != null) context.Data[ItemComposer.M_ITEM_ID] = itemId;
        return context;
    }

    private static MongoThesTextFilter GetThesaurusFilter()
    {
        MongoThesTextFilter filter = new();
        filter.Configure(new MongoThesRendererFilterOptions
        {
            Pattern = "<_t>(?<t>[^:<]+):(?<e>[^<]*)</_t>"
        });
        return filter;
    }

    [Theory]
    [InlineData("a <_t>t@en:e</_t> b", "a value of t@en b")]
    // entry not found
    [InlineData("<_t>t@en:z</_t>", "z")]
    // thesaurus not found
    [InlineData("<_t>x@en:z:1</_t>", "z:1")]
    [InlineData("<_t>t@en:</_t>", "")]
    public async Task Thesaurus_Apply_Ok(string text, string expected)
    {
        Assert.Equal(expected,
            await GetThesaurusFilter().ApplyAsync(text, GetContext()));
    }

    [Fact]
    public async Task Thesaurus_MissingThesaurus_RequestedOnce()
    {
        MongoThesTextFilter filter = GetThesaurusFilter();
        CadmusRendererContext context = GetContext();
        for (int i = 0; i < 3; i++)
            await filter.ApplyAsync("<_t>x@en:a</_t><_t>x@en:b</_t>", context);
        Assert.Equal(1, ((RepositoryProxy)context.Repository!).ThesaurusCount);
    }

    [Fact]
    public async Task Thesaurus_Concurrent_Ok()
    {
        MongoThesTextFilter filter = GetThesaurusFilter();
        CadmusRendererContext context = GetContext();
        await Parallel.ForAsync(0, 5000,
            TestContext.Current.CancellationToken, async (i, _) =>
            Assert.Equal($"value of t{i % 500}@en", await filter.ApplyAsync(
                $"<_t>t{i % 500}@en:e</_t>", context)));
    }

    [Fact]
    public async Task TokenExtractor_Concurrent_OwnItemText()
    {
        MongoTokenExtractorTextFilter filter = new();
        filter.Configure(new MongoTokenExtractorRendererFilterOptions
        {
            LocationPattern = "<location>([^<]+)</location>",
            TextTemplate = "[{text}]"
        });
        await Parallel.ForAsync(0, 5000,
            TestContext.Current.CancellationToken, async (i, _) =>
            Assert.Equal($"[item{i % 7}]", await filter.ApplyAsync(
                "<location>1.1</location>", GetContext($"item{i % 7}"))));
    }

    [Theory]
    [InlineData("1.1", "[item1]")]
    // location not found or invalid
    [InlineData("9.1", "[9.1]")]
    [InlineData("1.9", "[1.9]")]
    [InlineData("1.1-3.1", "[1.1-3.1]")]
    [InlineData("1.1@20x3", "[1.1@20x3]")]
    [InlineData("x", "[x]")]
    public async Task TokenExtractor_Location_TextOrLocation(string loc,
        string expected)
    {
        MongoTokenExtractorTextFilter filter = new();
        filter.Configure(new MongoTokenExtractorRendererFilterOptions
        {
            LocationPattern = "<location>([^<]+)</location>",
            TextTemplate = "[{text}]"
        });
        Assert.Equal(expected, await filter.ApplyAsync(
            $"<location>{loc}</location>", GetContext("item1")));
    }
}
