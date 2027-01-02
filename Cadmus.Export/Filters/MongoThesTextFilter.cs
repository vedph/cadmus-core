using Cadmus.Core.Config;
using Cadmus.Core.Storage;
using Fusi.Tools;
using Fusi.Tools.Configuration;
using Proteus.Core.Text;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Cadmus.Export.Filters;

/// <summary>
/// MongoDB based thesaurus renderer filter. This filter looks up
/// thesaurus IDs replacing them with their values when found. To this end,
/// it uses a regular expression pattern representing each thesaurus entry
/// ID with its thesaurus ID, and replaces it with the corresponding value
/// when found, otherwise with the raw entry ID. Thesauri are cached for a
/// short time, so that changes to them have effect without restarting.
/// <para>Tag: <c>it.vedph.text-filter.str.mongo-thesaurus</c>.
/// Old tag: <c>it.vedph.renderer-filter.mongo-thesaurus</c>.</para>
/// </summary>
[Tag("it.vedph.text-filter.str.mongo-thesaurus")]
public sealed class MongoThesTextFilter : TextFilter<string>,
    IConfigurable<MongoThesRendererFilterOptions>
{
    private static readonly TimeSpan _cacheSpan = TimeSpan.FromMinutes(1);

    // thread-safe, as a filter can be shared among concurrent previews;
    // the value is null for a thesaurus which was not found
    private readonly ConcurrentDictionary<string,
        (Thesaurus? Thesaurus, long Time)> _cache = new();
    private Regex? _idRegex;

    /// <summary>
    /// Configures this filter with the specified options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <exception cref="ArgumentNullException">options</exception>
    public void Configure(MongoThesRendererFilterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _idRegex = new Regex(options.Pattern, RegexOptions.Compiled);
    }

    private Thesaurus? GetThesaurus(string id, ICadmusRepository repository)
    {
        if (_cache.TryGetValue(id,
            out (Thesaurus? Thesaurus, long Time) entry) &&
            Stopwatch.GetElapsedTime(entry.Time) < _cacheSpan)
        {
            return entry.Thesaurus;
        }

        Thesaurus? thesaurus = repository.GetThesaurus(id);
        _cache[id] = (thesaurus, Stopwatch.GetTimestamp());
        return thesaurus;
    }

    /// <summary>
    /// Applies this filter to the specified text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="context">The optional renderer context.</param>
    /// <returns>The filtered text.</returns>
    protected override async Task<object?> DoApplyAsync(string? text,
        IHasDataDictionary? context = null)
    {
        if (_idRegex == null || string.IsNullOrEmpty(text)) return text;

        ICadmusRepository? repository =
            (context as CadmusRendererContext)?.Repository;
        if (repository == null) return text;

        return _idRegex.Replace(text, (m) =>
        {
            string tId = m.Groups["t"].Value;
            string eId = m.Groups["e"].Value;
            return GetThesaurus(tId, repository)?.Entries
                .FirstOrDefault(e => e.Id == eId)?.Value ?? eId;
        });
    }
}

/// <summary>
/// Options for <see cref="MongoThesTextFilter"/>.
/// </summary>
public class MongoThesRendererFilterOptions
{
    /// <summary>
    /// Gets or sets the connection string to the Mongo database
    /// containing the thesauri.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Gets or sets the regular expression pattern representing a
    /// thesaurus ID to lookup: it is assumed that this expression has
    /// two named captures, <c>t</c> for the thesaurus ID, and <c>e</c>
    /// for its entry ID.
    /// </summary>
    public string Pattern { get; set; }
        = @"\$(?<t>[@_a-zA-Z0-9]+):(?<e>[_a-zA-Z0-9]+)";
}
