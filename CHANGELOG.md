# History

## 19.0.1

- 2027-01-02: previews:
  - the preview profile of the API now covers all the generic parts and fragments (general, philology, codicology, epigraphy, geography, iconography, imaging, lexicography, taxonomy store). It is built from the scripts in the [cadmus-previews](https://github.com/vedph/cadmus-previews) repository, and requires the styles found there (`styles/preview-styles.css`) in the frontend. Tags, types, etc. are shown with their thesauri values.
  - 🐛 `JsonToXmlConverter`: properties whose name is not a valid XML name (e.g. the keys of a dictionary like the notes of flags or quires) no more cause an error. Their name is encoded, and the original one is in attribute `key`.
  - 🐛 `MongoThesTextFilter` and `MongoTokenExtractorTextFilter` can be used by concurrent requests, like in the API, where a preview might get the text of another item. Also, their data are cached for a short time only, so that changes to thesauri and base texts no more require a restart.
  - 🐛 `CadmusPreviewer` can be used by concurrent requests. Before this, its cache of renderers was not thread-safe.
  - 🐛 the preview of a layered text no more fails when the location of a fragment does not exist in the text, e.g. because the text was edited after its layers. Such fragments are just not linked to the text (see the new property `TokenTextPartFlattener.SkipInvalidLocations`; exports are not affected).
  - 🐛 `MongoTokenExtractorTextFilter` no more fails when a location does not exist in the text: the location itself is displayed in place of its text.
  - 🐛 the fragments of a layer having its own role (e.g. `fr.it.vedph.comment:scholarly`) are rendered like those of the same type, unless there is a specific renderer for that role.

## 19.0.0

- 2027-01-01: rendering configuration (`CadmusRenderingFactory`):
  - 🐛 the components from `Proteus.Rendering` (e.g. the block linear filter, which splits lines), `Proteus.Text` (e.g. the replacer), and `Proteus.Text.Xml` are now always registered. Before this, they required a custom factory provider: without it, tree filters were silently skipped, so that lines were lost in the output. Existing custom providers still work.
  - ⚠️ a component which cannot be found is now an error (`ComponentFactoryException`) rather than being ignored: this happens when its `Id` is missing or unknown, or when a key used in the options of another component is not defined. Configurations including such components were already losing part of their output. Disabled components can still be referenced, and requesting a key which is not in the configuration still returns null.
  - 🐛 ⚠️ text filters are now applied in the order of their keys in `FilterKeys`, rather than in that of their definitions in `TextFilters`. This changes the output only when the two orders differ.
- 2027-01-01: TEI stand-off export:
  - 🐛 annotation layers are now exported. Before this, they were serialized without their fragments, so no file was created for them.
  - 🐛 ⚠️ text and layers use the same identifiers, via the new `FragmentLinkTable` (from `CadmusRendererContext.GetFragmentLinks`). Each `seg` has a unique `xml:id` even when a segment is split at the end of a line.
  - before being rendered, each fragment gets properties `_key`, `_target`, `_from`, and `_to`, so that any annotation layer can be linked to the text with just an XSLT script. The new composer option `TextUri` sets the URI of the text in these pointers (default: the name of the text file).
  - ⚠️ layers without a renderer are ignored also in the text, which no more has `seg` elements without annotations.
  - ⚠️ the default heads and tails provide full TEI documents, with a minimal header. Custom heads and tails are not affected.
  - ⚠️ `TeiOffApparatusJsonRenderer`: the output is a `listApp` with one `app` per fragment, linked with `from` and `to`, and valid TEI. Its options are now `TeiOffApparatusJsonRendererOptions` (same properties, all of them having effect), whose default root element is `tei:listApp`.
  - ⚠️ API: `MLJsonRenderer.AddTeiLocToElement` was replaced by `AddTextPointers`; `TeiAppHelper.BuildAppElement` now gets the text and has no more `addLoc`, while the new `BuildEmbeddedAppElement` gets the nodes to be replaced. New `CadmusTextTreeBuilder.BuildWithLayers`, and `ItemComposer.IsLayerIncluded`.
  - characters not allowed in file names are replaced in the names of layer files.
- 2027-01-01: TEI apparatus (both embedded and stand-off):
  - 🐛 a fragment could get the text of another one when its layer had more than 10 (e.g. `@1` was confused with `@10`).
  - 🐛 `ZeroVariantType` is no more added to `lem`.
  - 🐛 ⚠️ `app` has only content allowed by TEI: a single `lem`, always coming first (any other accepted entry is a `rdg`; when there are none, `lem` is the first entry whose reading is equal to the base text, if any); `note` rather than `witDetail` for the annotation about an author; `note` (or `witDetail` with witnesses) rather than an empty `rdg` for an entry which is just a note.
  - 🐛 ⚠️ embedded apparatus: when no entry is accepted or equal to the base text, a `lem` with the base text is added. Before this, the base text was lost.
  - 🐛 ⚠️ embedded apparatus: an entry crossing the end of a line, or whose text is split by other layers, is now rendered once, with an `lb` in its `lem` for each line end. Before this, it was repeated.
  - 🐛 ⚠️ the `rdg` of an addition before or after the text is now the full reading, i.e. text and addition (e.g. `et deliciae`), rather than the addition only, which meant a replacement. The new option `AdditionSeparator` sets their separator (default: a space). The same applies to the text of versions in parallel segmentation (`AppParallelTextTreeFilter`, with the same option), which lost the base text; accepted additions there are the base text itself.
- 2027-01-01: TEI parallel segmentation (`TeiAppParallelTextTreeRenderer`):
  - 🐛 ⚠️ the output now has witnesses, authors, lines, details and notes, and always has a `lem`. It is like that of the embedded apparatus, but the witnesses without a variant are added to `lem`, so that each `app` has all of them. New options: `Witnesses` and `NoImplicitWitnesses`; the witnesses of a single item can be set with context data `witnesses`.
  - ⚠️ the `app-parallel` tree filter is no more required. Configurations including it still work, but its `WitReplacements` and `AuthReplacements` have no effect on the TEI output: set them in the renderer.
- 2027-01-01: TEI apparatus renderers:
  - new options `WitReplacements` and `AuthReplacements` in all of them.
  - new base class `TeiAppTextTreeRenderer` for custom renderers with an embedded apparatus.
  - ⚠️ an entry of type note which is not accepted is always rendered as a note, even if it has a value.
- 2027-01-01: blank lines, empty texts, and groups of items:
  - 🐛 ⚠️ `BlockLinearTextTreeFilter`: blank lines are no more lost, so that line numbers are right also after them. Each blank line is a node with an empty text and the `eol-tail` feature; this is true also for the first line, which before only set this feature in the root node.
  - 🐛 an item with an empty text no more stops the export, nor the preview.
  - 🐛 `GroupHeadTemplate` and `GroupTailTemplate` are now rendered. Before this, they had no effect.
  - new methods with a default implementation in `ITextTreeRenderer<T>`: `OnGroupChanged`, and `RenderGroupTail`, which closes the current group. Custom composers closing their output in `Close` should call the new `ItemComposer.CloseGroup` before.
  - item composers now call `Reset` on their text tree renderer when opening.
- 2027-01-01: new option `LayerKeys` for item composers in the rendering configuration, to select the layers to export by their role ID, optionally preceded by their type ID. By default all the layers are included, as before. In code, this is property `LayerKeys` of `IItemComposer`, whose default implementation does not support any selection; it is implemented by `ItemComposer`.
- 2027-01-01: CLI tool, `render` command:
  - 🐛 ⚠️ the repository is now available to filters, so that the thesaurus and token extractor filters have effect also in exports, as in previews. Before this, they were silently skipped.
  - warnings and errors logged by the composer are shown in the console, besides being written to the log file.
- 2027-01-01: 🐛 ⚠️ `FlagRendererContextSupplier`: the `Off` mappings are now applied also to items without any flag. Before this, such items were ignored.
- 2027-01-01: 🐛 `MergeLinearTextTreeFilter` and `ExportedSegment.MergeSegments`: features without a value no more raise an error, and the source tree is no more changed by merging.
- 2027-01-01: plain text export:
  - new renderer `TxtLinearTextTreeRenderer` (`it.vedph.text-tree-renderer.txt-linear`), so that plain text can be exported without any custom code.
  - 🐛 ⚠️ `FSPlainTextItemComposer`: when grouping items, `TextTail` is now written at the end of each file, rather than only in the last one. Also, its placeholders refer to the last item of the file; before this, they were empty.
  - 🐛 `FSPlainTextItemComposer`: characters not allowed in file names are replaced in group IDs; a file is no more overwritten when its group is found again, or when two groups have the same file name; the composer can be used for more than one session.
- 2027-01-01: 🐛 API preview profile (`wwwroot/preview-profile.json`): the apparatus preview showed only the lemma, because its script was written for an older conversion of JSON into XML; the comment preview did not show links, because it still used external IDs. ⚠️ API projects have their own copy of this file, which must be updated.
- 2027-01-01: ♻️ ⚠️ removed duplicated code: `Cadmus.Export.ML.Renderers.XmlTextTreeRendererOptions` and `StandardCadmusRenderingFactoryProvider` (`Cadmus.Api.Services`) are obsolete. Use `Proteus.Rendering.XmlTextTreeRendererOptions` and `StandardRenderingFactoryProvider` (`Cadmus.Export`). The options of the TEI renderers now derive directly from the `Proteus.Rendering` class.
- 2027-01-01: ✨ ⚠️ `CadmusRenderingFactory`: composite text tree filters and renderers can be used from JSON, by setting option `InnerKey` to the key of the component they wrap. A composite without it is an error, because it had no effect.
- 2027-01-01: 🐛 ⚠️ TEI apparatus: the type for omissions (`ZeroVariantType`) is no longer lost when the entry has a tag: in this case, the tag is in `subtype` (e.g. `<rdg type="omissio" subtype="margin"/>`).
- 2027-01-01: ✨ ⚠️ TEI apparatus (stand-off, embedded, parallel segmentation): when a witness has variants for different words (`Subrange`) in more entries of the same fragment, they are combined in a single reading, whose `n` lists the entries (e.g. `n="1 2"`). Entries are not combined when their words overlap, or when they have different tags or notes about the witness; authors are never combined. Added `ApparatusVariantBuilder` and `ApparatusVariant`.
- 2027-01-01: 🐛 ⚠️ TEI apparatus (stand-off, embedded, parallel segmentation): an entry with a `Subrange` is exported with its full reading, i.e. the variant affects only its words, while the others are those of the base text. Before this, the variant seemed to replace the whole text. `ZeroVariantType` is added only when the full reading is empty.
- 2027-01-01: 🐛 ⚠️ `SentenceSplitTextFilter`: sentences are now split also after the first "black" section (e.g. a parenthesis). Before this, most of the text after it, even in the next items, was not split. Also, a sentence ending right after such a section (e.g. `(b).`) is no longer joined to the next one.
- 2027-01-01: 🐛 `FrDecoration` in `XsltJsonRenderer` now has effect also without JSON expressions.

## 18.2.1

- 2026-12-27: updated packages.
- 2026-12-26: updated `docs` and packages.

## 18.2.0

- 2026-12-15: ⚠️ security hardening of the API. Derived APIs should replace their hand-written security pipeline in `Program.cs` with a call to `ServiceConfigurator.UseSecurityPipeline(app, config)` right after `builder.Build()`: see the deployment documentation.
  - new `Cadmus.Api.Security` library (lightweight, also used by `Cadmus.Bricks.Api`), with:
    - security headers middleware (`SecurityHeaders` settings): `X-Content-Type-Options`, `X-Frame-Options`, `Content-Security-Policy` (with `frame-ancestors`; a relaxed policy for the Scalar/OpenAPI pages), `Referrer-Policy`, `Permissions-Policy`, `X-Permitted-Cross-Domain-Policies`, `Cross-Origin-Opener-Policy`, and `Cache-Control: no-store` for responses not setting their own caching. Each header can be overridden or omitted, and all of them disabled.
    - the `Server: Kestrel` header is no longer sent.
    - configurable HSTS (`Server:HstsMaxAgeDays`, default 365; `Server:HstsIncludeSubDomains`; `Server:HstsPreload`) and HTTPS redirection port (`Server:HttpsPort`).
    - exception handler returning a generic RFC 9457 problem in production, rather than re-executing the non-existing `/Error` path.
    - forwarded headers and CORS configuration moved from `Cadmus.Api.Config` (which delegates to them). When the `ForwardedHeaders` section is missing, the private networks are trusted (as in the default `appsettings.json`), so that APIs behind a dockerized reverse proxy get the client IP and scheme. CORS origins are normalized by removing trailing slashes, which prevented them from matching.
    - `SafeProxyService` and `SecretMasker`.
  - `ServiceConfigurator.UseSecurityPipeline`: adds forwarded headers, security headers, exception handler, HSTS, HTTPS redirection, CORS, authentication, rate limiter (after authentication) and authorization in the right order.
  - 🐛 `ProxyController` (`api/proxy`) was an anonymous open proxy, which could be used to reach internal services (SSRF, e.g. databases in the Docker network or cloud metadata endpoints), forwarded all client headers (including the user's JWT) to third parties, copied the target response headers (like `Set-Cookie`), and could serve arbitrary HTML from the API origin. It now requires authentication, and uses `SafeProxyService`, which accepts only `http`/`https` URIs, refuses private, loopback and link-local destinations (checked on the connected address, also when following redirects), optionally restricts targets to `Proxy:AllowedHosts`, forwards only `Accept-Language` (configurable, never credentials), returns only data content types, and limits time and size. The `Cadmus.Bricks.Api` proxy uses the same service, but remains anonymous as this is a public API.
  - 🐛 `ServiceConfigurator.DumpEnvironmentVars` logged secrets (JWT key, passwords, connection strings) in clear text: they are now masked.
  - updated packages.
  - NuGet trusted publishing.

## 18.1.2

- 2026-12-02:
  - bricks API: use new API data providers for MUFI and MOL.
  - updated packages.
- 2026-11-26:
  - updated Docker files.
  - updated packages.
  - added Iconclass support to `Cadmus.Bricks.Api`.

## 18.1.0

- 2026-11-23:
  - updated packages (breaking changes in `Fluid`).
  - edit history API, used by the frontend history view (`@myrmidon/cadmus-ui-history`). The API is backwards compatible: the new repository members have default implementations.
  - new `HistoryController`, with read-only endpoints for the history of a single item or part. Each page is sorted by time (newest first) and can be filtered by time range (`minModified`, `maxModified`), user and status, so that clients can load it on demand:
    - `GET api/items/{id}/history`: a page of history items (`HistoryItemInfo`) for the item with the specified ID.
    - `GET api/history/items/{id}`: the history item with the specified (history) ID.
    - `GET api/parts/{id}/history`: a page of history parts (`HistoryPartInfo`) for the part with the specified ID.
    - `GET api/history/parts/{id}`: the history part with the specified (history) ID, with the part as it was saved in its `part` property (`HistoryPartModel`).
    - there is no restore endpoint: to restore a version, clients just save it again with `POST api/items` or `POST api/parts`, so that it gets indexed and historized like any other edit.
  - `ICadmusRepository`: added `GetHistoryPartContent` and `GetHistoryPartContentAsync`, returning a history part with its raw JSON content (`HistoryPartContent`) without instantiating the part, like `GetPartContent` does for parts. `MongoCadmusRepository` returns the stored content as it is; the default implementation serializes the part got from `GetHistoryPart<IPart>`.
  - database (`MongoDatabaseManager`): new index for the history items by reference ID and time (newest first), like the one already present for parts. `EnsureIndexes` adds it to existing databases.
  - remember that history stores the *saved* state of an item or part at each save (so the newest history entry is the current state), while some operations do not affect history: setting the flags or group ID of items in batch, setting the thesaurus scope of parts, and any save with `history=false` (e.g. imports).

## 18.0.0

- 2026-11-14:
  - ⚠️ upgraded to .NET 11.
  - added to `Cadmus.Import.Excel` generic Proteus entry region parsers for importing items from Excel rows and columns (`it.vedph.entry-region-parser.xlsx.*`: `row-item`, `col-metadata`, `col-categories`, `col-flags`, `col-note`, `col-periods`, `col-internal-link`, `col-ext-link`, `col-link-attr`, `col-taxo-link`, `col-parent-item-id`, `col-keywords`, `col-measures`), with `ImportHelper` and `DateBinsConverter`. These were extracted from Cadmus TES and are now shared by TES and VPI.
  - 🐛 `col-measures`: configured `names` and `separators` were appended to their defaults by configuration binding, so that the count of values never matched. Options now have no default collections, and defaults are applied when parsing. Added a test binding options from JSON to prevent this for all the options.

## 17.2.0

- 2026-11-06: ⚠️ revised the MongoDB storage (`Cadmus.Mongo`), fixing several bugs, adding an asynchronous API, and optimizing queries. The API is backwards compatible: new interface members have default implementations.
  - 🐛 layers:
    - `GetLayerPartBreakChance` scanned the base text history skipping documents of the whole history collection (`Skip` was applied before filtering and sorting), so that it compared wrong versions of the text, or crashed with an index out of range. Layer parts could thus be reported as potentially broken when their text did not change (or vice versa). Now the versions of the base text are read once, from the newest, until the text changes.
    - `GetLayerPartHints` compared the current text with any of its versions saved before the layer part (the first found), rather than with the latest one, producing wrong hints when the text had been changed more than once before saving the layer.
    - `ApplyLayerPartPatches` never saved the patching user and time (they were set on a discarded object): now the part (and its content) gets them, the patched part is stored in history as updated, and a part deleted in the meantime is no longer resurrected. The API returns 404 for a missing part (rather than 201 with null).
  - 🐛 history:
    - `GetHistoryItems` matched the facet filter against the item's description.
    - `GetHistoryPart<IPart>` always failed (parts were deserialized into the requested interface rather than into their type), and the returned history part had the current time and the part's ID instead of those of the history record.
    - `MongoCadmusRepository.AddHistoryItem` never added anything (and failed when updating), as the history item got a new ID and its ID was used as the reference ID.
  - 🐛 queries:
    - `GetParts` with `SortExpressions`: each expression replaced the previous one rather than being appended, field names other than part properties failed with a null reference. Now expressions are combined, accept any part property (case insensitive) optionally followed by a path into the content (e.g. `Content.y` for hierarchy parts, as documented), throw `ArgumentException` for unknown properties, and the ID is appended to grant a stable paging. `GetHistoryParts` now honors `SortExpressions` too.
    - a page size of 0 means "all" consistently (as it already did for items, thesaurus IDs and the items browser): previously it failed or returned nothing for thesauri, parts, history parts and group IDs.
    - `GetThesaurus` looped forever for a cycle of aliases (now it returns null), and did not fall back to other languages for IDs ending with `@en`, contrary to its documentation. Candidate IDs are now looked up with a single query.
    - `GetSetting` returned the key as an `_id` property of the setting value; `AddSetting` failed for a value having an `_id` different from the key.
    - `GetItemLayerInfo` crashed for a layer part without fragments; `AddPartFromContent` failed with `KeyNotFoundException` for content without a type ID (now `InvalidOperationException`, like for unknown types); `GetPart` failed with `ArgumentNullException` for unknown part types (now `InvalidOperationException`).
    - items hierarchy browser (`MongoHierarchyItemBrowser`): siblings with the same X were not sorted by sort key (the sort used the invalid path `items[0].sortKey`), and an orphan hierarchy part or one without `childrenIds` made the whole browse fail (now orphans are skipped).
  - async API (`ICadmusRepository`, as default interface members wrapping the synchronous ones, so that other implementations need no change): an `...Async` counterpart with cancellation for each method, e.g. `GetItemAsync`, `AddPartAsync`, `GetLayerPartBreakChanceAsync`. `MongoCadmusRepository` implements them natively, and its synchronous methods now wait for them, so that both share the same code. The API controllers and the database seeding use the asynchronous methods, so that no request thread is blocked while waiting for MongoDB. Synchronous methods remain fully supported (e.g. for CLI tools).
  - robustness and performance:
    - the MongoDB client is shared by all the repositories with the same connection string (previously a new client, with its own connection pool and monitoring, was created for each repository instance, i.e. at each API request), and the camel case convention is registered once (previously at each instance, growing a global list).
    - `DeleteItem` deletes all the item's parts and stores them into history in two operations, rather than three queries per part; `SetPartThesaurusScope` is a single update, rather than a read and a replace per part; `AddItem`/`AddPart` read only the creator of an existing record once, rather than twice the whole record.
    - parts lists and `GetItemLayerInfo` no longer load the parts content (`GetItemLayerInfo` counts fragments in the database); `GetGroupLayersCountAsync` no longer joins all the layer parts of the database with their items; `GetDistinctGroupIdsAsync` filters before grouping, and gets total and page in a single query.
    - all the text filters (item title, description and group, thesaurus ID and language) are matched as literals, escaping regular expression characters.
    - a repository used without being configured throws `InvalidOperationException` (rather than `NullReferenceException`).
  - database (`MongoDatabaseManager`): new indexes for items sorted by sort key and ID, items group ID, hierarchy parts by parent (partial index), base text history (reference ID and time). The new `EnsureIndexes` adds missing indexes to an existing database; the API calls it at startup for an existing data database.
  - tests: added tests for all the fixes and for the previously untested members (history, settings, async API, database manager, browser); fixed two tests which passed only because of the bugs above.

## 17.1.0

- 2026-11-06: ⚠️ revised the semantic graph (`Cadmus.Graph*`), fixing several bugs (some causing data loss), making updates safe for concurrent users, and optimizing the database. See the [graph README](Cadmus.Graph/README.md) for the updated documentation, including the new sections _Updating the Graph_ and _Database_. The API is backwards compatible: new interface members have default implementations.
  - 🐛 **data loss** fixes in updating and deleting the graph (`EfGraphRepository`):
    - deleting an item or part (`DeleteGraphSet`) deleted all the nodes having its SID, including nodes used by other sources or by users, with all their triples in cascade. For instance, a predicate first used by a deleted part was deleted together with all the triples using it in the whole graph. Now a node no longer generated by a source is deleted only when no triple uses it (and it is not a class or a property); otherwise it is kept, and handed over to the source of one of the triples using it, as an implicit node. The same rule applies when updating.
    - when a node was first created implicitly (e.g. as the object of a triple) by a source, and later generated explicitly by another one, it remained owned by the first one, and was deleted with it. Now the explicit source takes its ownership.
    - unique UIDs (ending with `##`) got a new suffix at each save, so that the node was deleted and recreated with a different URI at each save, losing any triple added to it by users. Now the same source always gets back the same UID, as documented. Also, the same unique UID requested more than once by the same source in the same save (e.g. a timespan for each chronotope of an event, all with the same SID) gets distinct, stable UIDs.
    - when a save generated no nodes or triples (e.g. the user removed all the mapped entries of a part), those previously generated were never removed. Now `GraphUpdater` adds the source ID to the graph set (new `GraphSet.SourceIds`), and the repository replaces the whole graph of each listed source.
    - triples generated by a source without nodes having the same source (e.g. triples about the item's node, emitted by a part) were never saved.
    - changed triples (e.g. a different tag) were never updated, and triples were compared ignoring literal type and language.
  - 🐛 mappings:
    - `FindMappings` returned as root mappings also the children mappings having the same `sourceType` of their root (children have source type 0 unless explicitly set), so that these were run twice, the second time out of their context.
    - group and title filters were matched in reverse (the item's group was used as the regular expression), and the flags filter required the mapping to have all the item's flags rather than the opposite. Filters on values missing from the source (e.g. a role filter for a part without role) matched. Now all the filters follow their documentation, and an invalid regular expression in a mapping no longer breaks all the updates.
    - the mappings cache never worked (different keys were used for reading and writing); now mappings are cached by source type, and invalidated when changed.
    - `Export` exported only the first page of mappings, repeated.
    - all the unnamed children mappings were merged into a single mapping when added; replacing or deleting a mapping left its children in the database as orphans (which then appeared as root mappings); updating a shared named child did not remove its old children.
    - the outputs of mappings (nodes, triples, metadata) were loaded in no specific order, while templates may refer to previous nodes and metadata.
    - the tag of output nodes (`uid [label|tag]`) was ignored.
  - 🐛 other fixes:
    - saving a literal longer than about 2.7 KB failed with "index row size exceeds maximum", because of a useless index on the filtered literal.
    - node classes population never ended for cycles in `rdfs:subClassOf`, kept a class once per path, and was updated for the object rather than for the subject of deleted triples. Adding a triple (`AddTriple`) did not update classes.
    - `UpdateNodeClassesAsync` failed on any non-empty graph (a command was executed while still reading nodes).
    - `ImportNodes` failed for existing nodes, and populated classes for node ID 0; `AddNamespace` failed for an existing prefix rather than updating it; `AddThesaurus` created `rdfs:subClassOf` as a class.
    - literals: language tags with subtags (e.g. `"x"@en-US`) were not recognized, and quotes, `@` or `^^` inside the value were removed or misinterpreted (new `LiteralHelper.ParseLiteral`).
    - `GraphSet.GetNodesByGuid`/`GetTriplesByGuid` crashed for SIDs shorter than 36 characters; graph source adapters returned the string `"null"` rather than null; `UidEntry.ToString` omitted `#` before the suffix.
    - values longer than their columns (e.g. labels longer than 500 characters) made the whole update fail: now they are truncated.
    - the regular expression filters for literals and mappings were concatenated into SQL code: now they are parameters.
  - concurrency: the update of each source is a single transaction, and concurrent updates of the same source are serialized; concurrent insertions of the same URIs, UIDs and nodes are safe (PostgreSQL transaction-level advisory locks). Previously, users saving at the same time could get errors, duplicate triples, or the same unique UID.
  - performance: each save now takes a small, fixed number of queries, rather than several queries per node and triple (URIs and nodes are resolved in batches, mapping trees are loaded at once, node classes are updated in batches and only for the nodes affected). Removed the loading of all the triples of each node in node searches. The DB context options are reused, and `EnableSensitiveDataLogging` is no longer used.
  - async API (`IGraphRepository`, as default interface members wrapping the synchronous ones, implemented natively by `EfGraphRepository`): `UpdateGraphAsync`, `DeleteGraphSetAsync`, `GetGraphSetAsync`, `FindMappingsAsync`. Also `GraphUpdater.UpdateAsync` and `EfGraphRepository.BuildUidAsync`. The graph editor's methods stay synchronous.
  - schema (`Cadmus.Graph.Ef.PgSql`): indexes and procedures are now in an idempotent script (`SchemaUpdate.pgsql`), applied to existing databases by the new `PgSqlGraphSchema.ApplyAsync`. Added: trigram indexes for "contains" searches on node labels and URIs, `triple(o_id, p_id)` (replacing `triple(o_id)`), `node_class(class_id)`, `node(lower(tag))`, indexes for mapping links and outputs; all the indexes added in 2026-07 for databases created before. Removed the btree index on `triple.o_lit_ix`. The unique index on URIs is created only when there are no URIs differing only by case (else a warning is emitted). `populate_node_class` is replaced.
  - API (`Cadmus.Api.*`): graph updates and deletions are asynchronous; the graph factory is cached per profile (previously a DI host was built at each graph request); the graph repository uses the memory cache for mappings; at startup an existing graph database is upgraded (`HostSeedExtensions.EnsureGraphDatabaseAsync`); seeded mock items now also project their parts into the graph (previously only the items).
  - CLI: `create-db graph` upgrades an existing graph database.
  - Graph Studio API (`Cadmus.GraphStudio.Api`, `api/mappings/run`), aligned with the graph updater:
    - 🐛 `flags` was bound as a string, while the Graph Studio app sends a number, so that any run with flags failed with a 400 error. Now it is a number (a numeric string is still accepted).
    - the metadata include the components of a composite group ID (`item-group@1`, `item-group@2`...), as set by `ItemGraphSourceAdapter`.
    - mappings and their children are applied in the order of their `ordinal`, and then of their definition, as in the graph database.
    - the result has a new `warnings` list, telling when the filters of a root mapping would prevent it from being applied to a source with the specified metadata (with the same rules of `EfGraphRepository.IsMatch`). The mapping is run anyway; the result is otherwise unchanged.
  - walker demo graph (`Cadmus.Api`, `api/demo/graph`): its database is seeded once even under concurrent requests (the walker sends them in parallel), and upgraded when it already exists; the add node/triple endpoints return the location of the demo node/triple rather than of the real graph one.
  - tests: fixed `Cadmus.Graph.Api.Test` and `Cadmus.Graph.Extras.Test`, which did not build, and added them to the solution; added tests for all the fixes, including concurrency and schema upgrades.

### Migrating to 17.1.0

1. **update all the Cadmus packages** to 17.1.0. No code change is required.
2. **databases**: existing graph databases are upgraded in place at the first API startup (or with `cadmus-tool create-db graph <name>`, or calling `PgSqlGraphSchema.ApplyAsync`). This only adds missing indexes and replaces a procedure, but on big graphs creating indexes may take some time. If the startup log shows the warning about URIs differing only by case, the unique URI index was not created: lookups still work, but you should merge these duplicate nodes. Note that the upgrade requires the `pg_trgm` extension (already required by the index database).
3. **mappings**: as filters now work as documented, review the mappings using `groupFilter`, `titleFilter` or `flagsFilter`, and those with filters on values which may be missing (facet, part role, group, title): some of them may now apply to different sources. Children mappings explicitly having the same `sourceType` of their root are no longer run also as roots. Any orphan mappings left by previous versions appear as root mappings: you can remove them, or re-import your mappings document after deleting all the mappings.
4. **graph data** (optional): previous versions may have left in the graph stale nodes and triples, or nodes with UIDs suffixed by churn. To get a clean graph, you can delete it and rebuild it from data (e.g. with `cadmus-tool graph-many`), after re-importing mappings and presets. Otherwise, each item or part gets fixed when saved again.
5. **data database** (MongoDB): the new indexes are added to an existing database at the first API startup (or by calling `MongoDatabaseManager.EnsureIndexes`); on big databases this may take some time. Behavior changes to review in custom code: `GetSetting` no longer includes `_id` in the returned JSON; layer patches are stored in history; a page size of 0 returns all the matching records; `GetThesaurus` for an ID ending with `@en` now falls back to `@eng` and to no language like for any other language.
6. **code** (optional): prefer the asynchronous members of `ICadmusRepository` (e.g. `await repository.GetItemAsync(id)`) in server code. Custom `ICadmusRepository` implementations need no change, but can override the new members with natively asynchronous code. Also, use `await updater.UpdateAsync(item, part)` and `await repository.DeleteGraphSetAsync(id)` instead of their synchronous versions. Custom `IGraphRepository` implementations need no change; custom `EfGraphRepository` derived classes should override `LockAsync` and `InsertMissingNodesAsync` to be safe for concurrent writers.

## 17.0.0

- 2026-11-05: ⚠️ **breaking**: the items index (`Cadmus.Index*`) was rewritten in plain SQL for PostgreSQL, dropping Entity Framework and the unused SqlKata dependency, fixing several bugs, and optimizing its schema. See [the index documentation](docs/index.md) for the query syntax and the schema.
  - packages:
    - `Cadmus.Index.PgSql` is now the single implementation for both writing and searching (Npgsql only). Its components are tagged `item-index-writer.pgsql` and `item-index-reader.pgsql`.
    - removed `Cadmus.Index.Ef` and `Cadmus.Index.Sql`.
    - `Cadmus.Index.Ef.PgSql` is now a **deprecated** shim without EF, aliasing `Cadmus.Index.PgSql` under the legacy tags `item-index-writer.ef-pg` and `item-index-reader.ef-pg`, so that existing profiles keep working. It will be removed in the next major version.
    - the query parser (`IndexQueryParser`, producing a syntax tree in `Cadmus.Index.Search`) is now in `Cadmus.Index`, independent from any storage; `PgSqlQueryBuilder` turns it into parameterized SQL.
    - removed dead code: the MySQL-era SQL writer/reader base classes, `PgSqlHelper`, `DbDataReaderExtensions`, `IndexItem`, `IndexPin`.
  - interfaces (`Cadmus.Index`):
    - `IItemIndexWriter` and `IItemIndexReader` methods are now asynchronous with cancellation (`WriteItemAsync`, `WritePartAsync`, `DeleteItemAsync`, `DeletePartAsync`, `WriteItemsAsync`, `CreateIndexAsync`, `ClearAsync`, `SearchItemsAsync`, `SearchPinsAsync`). The old members are kept as obsolete default interface members, which wait for completion like before; `Close` is obsolete and does nothing, as connections are pooled and released after each operation.
    - `ItemIndexer`: `BuildAsync`, `AddItemAsync`, `ClearAsync` (old members obsolete). Each page of 100 items is written in a single batch; if it fails, its items are written one by one, logging and skipping the faulty ones. Fixed: `AddItem` and `Build` did not await the writer.
    - `ItemIndexFactory` supplies the profile flag definitions (`flags`) to component options having a `FlagDefinitions` property, so that flag labels can be used in queries (previously flag labels always resolved to 0).
    - `CadmusQueryException` has a `Position` property.
  - fixed query bugs:
    - 🔒 **SQL injection**: any text outside clauses was copied into the SQL code (e.g. `[title=x] OR (subquery)` allowed reading any data to authenticated users). Now the query is parsed, and all the values are SQL parameters.
    - in items search, two clauses on different pins combined with `AND` (e.g. `[tag=odd] AND [year==1200]`) never matched: now each pin clause can be satisfied by any pin of the item.
    - items without pins (e.g. without parts) were never found, even by title or flags.
    - values with `_` or `%` never matched with `=`, `<>`, regular expressions and similarity; backslashes were doubled, so that regular expressions like `\d` never matched.
    - numeric operators (`==`, `<`, etc.) failed with a PostgreSQL error (they used MySQL syntax).
    - syntax errors and invalid regular expressions now produce an `error` message in the API response, instead of HTTP 500.
  - query language additions: `NOT`; implicit `AND` between consecutive operands; `@name` to target pins whose name is equal to a field alias (e.g. `[@title=x]`: parts emitting pins named `title`, `type` or `name` could not be searched by them); fields `creatorId`, `userId`, `timeCreated`, `timeModified`; date comparisons for time fields (`[timeModified>=2024-05-01]`). A query without `[` now means "title contains" rather than "title equals".
  - writer:
    - each save is a single round trip, executed atomically; writes to the same item are serialized, so that concurrent saves of the same part can no longer duplicate pins.
    - values longer than their columns are truncated (previously, a pin name longer than 100 characters made the whole write fail, leaving the index out of sync with the data); NUL characters are removed; pins always get the ID of the item and part being written.
    - the database is ensured (created or upgraded) once per process, rather than checked at each write.
  - schema: idempotent script, applied at each API startup (`HostSeedExtensions.EnsureIndexDatabaseAsync`) and by the writer, which **upgrades legacy databases in place**:
    - IDs are `varchar(36)` rather than `bpchar(36)` (comparisons with text parameters prevented the use of their indexes), pin IDs are `int8` (pins are reinserted at each save, so their IDs grow continuously), the sort key is not nullable.
    - new indexes for the actual queries: `pin(item_id)`, `pin(part_id)` (previously missing: every save and every pin join scanned the whole table), `pin(name, value)`, trigram indexes on pin values, item titles and descriptions, `item(sort_key, id)` for sorted paging. Removed indexes useless to the queries (e.g. on flags).
  - API (`Cadmus.Api.*`): the index factory is cached per profile, and the profile is loaded once per process, rather than building a new host and reading the profile at each index operation; searches are cancelled when the request is aborted; `EnableSensitiveDataLogging` is no longer used.
  - CLI: `create-db index` also upgrades an existing index database; `build-index-sql` shows the parameterized SQL for items or pins (`-p`).

### Migrating to 17.0.0

Solutions depending on these packages (API and CLI projects) should:

1. **update all the Cadmus packages** to 17.0.0, and remove any reference to `Cadmus.Index.Ef` or `Cadmus.Index.Sql`, which no longer exist. Replace `Cadmus.Index.Ef.PgSql` with `Cadmus.Index.PgSql` where possible; keeping it still works, as a deprecated shim.
2. **index factory providers**: projects with their own provider (e.g. `StandardItemIndexFactoryProvider` in CLI tools) should register both assemblies, so that both the new and the legacy tags are resolved:

   ```cs
   ItemIndexFactory.ConfigureServices(services,
       // Cadmus.Index.PgSql
       typeof(PgSqlItemIndexWriter).Assembly,
       // Cadmus.Index.Ef.PgSql (legacy tags)
   #pragma warning disable CS0618
       typeof(Cadmus.Index.Ef.PgSql.EfPgSqlItemIndexWriter).Assembly);
   #pragma warning restore CS0618
   ```

   Providers registering only the legacy assembly keep working with profiles using the legacy tags. API projects using `Cadmus.Api.Services` need no change.
3. **profiles** (optional, recommended): replace `item-index-writer.ef-pg` with `item-index-writer.pgsql`, and `item-index-reader.ef-pg` with `item-index-reader.pgsql`. This requires a provider registering `Cadmus.Index.PgSql` (see above).
4. **code** using the index directly (obsolete members produce warnings, but keep working as before):
   - `await writer.WriteItemAsync(item)` instead of `writer.WriteItem(item)`, and so on for the other members; remove `Close()` calls. Note that calls to the obsolete members are now blocking until completion, so that non-awaited calls (e.g. `_indexWriter.WriteItem(item);` in importers) still work.
   - `await indexer.BuildAsync(repository, filter, progress, cancel)` instead of `indexer.Build(repository, filter, cancel, progress)` (mind the parameters order); `ClearAsync` instead of `Clear`.
   - `PgSqlIndexSchema.GetSql()` instead of `EfPgSqlItemIndexWriter.GetPgSqlSchema()`.
   - `PgSqlQueryBuilder.BuildItemQuery`/`BuildPinQuery` instead of `BuildForItem`/`BuildForPin`.
5. **databases**: no action required. Existing index databases are upgraded in place at the first API startup: for big indexes this rewrites the `item` and `pin` tables once, which may take some time (the startup waits for it). Alternatively, run `cadmus-tool create-db index <name>` before deploying, or drop the index database and rebuild it with `cadmus-tool index`.
6. **frontend**: no change required. Queries using plain text now search titles containing it rather than equal to it.

## 16.0.15

- 2026-11-02: ⚠️ fixed and hardened databases initialization at API startup (`Cadmus.Api.Services`, `Cadmus.Api.Config`, `Cadmus.Api`):
  - fixed: the graph database was created only while seeding mock items, i.e. only when the data database did not exist and `Seed:ItemCount` was greater than 0. So with `Seed:ItemCount=0` (typical in production), or when the data database already existed, the graph database was never created and every save failed. Now each database (index, graph, data) is ensured independently at each startup, whatever the state of the others: index and graph come first, so they exist before seeded items are written to them.
  - fixed: if data seeding failed after creating the MongoDB database, retries and later startups found it existing and silently skipped seeding. Now an incomplete data database is dropped so that it gets recreated.
  - PostgreSQL databases (auth, index, graph) are created via the new `PgSqlDatabaseInitializer`, which holds a server-wide advisory lock during check-and-create (safe for concurrent startups), and drops a partially created database if its schema fails.
  - new `CadmusDatabaseConfig` is the single source of truth for database names and connection strings, used by both `ServiceConfigurator` and the seeders.
  - new `SeedRetryPolicy` retries only transient connection errors (PostgreSQL and MongoDB not yet ready) with delays of 10, 30, 60 seconds; other errors fail fast.
  - all the seed output now goes through `ILogger`, with clear per-database messages for container logs. `HostSeedExtensions` exposes the individual steps (`EnsureIndexDatabaseAsync`, `EnsureGraphDatabaseAsync`, `SeedDataDatabaseAsync`) for other API projects.
  - fixed: TaxoStore services were registered twice in `Program.cs`, so two hosted initializers raced on the same database (the loser shuts down the API).
  - CLI `create-db`: no longer fails if the database exists, falls back to `ConnectionStrings:Index` for the graph like the API, and shows the target server.
  - updated packages: `Fusi.DbManager*` 6.1.0 (database owner and locale no longer hard-coded, partially created databases removed on error, `ClearDatabase` restarts all owned sequences); `TaxoStore.*` 2.0.2, built against CsvHelper 34: this fixes the API shutting down at its first startup, when seeding the TaxoStore database failed with `MissingMethodException` (TaxoStore 2.0.1 was built against CsvHelper 33).

## 16.0.14

- 2026-10-30:
  - added `IsMergeEnabled` to `MongoEntrySetExporterOptions` for multi-pass imports.
  - fixes to some test race conditions.
  - updated packages.

## 16.0.13

- 2026-10-23: updated packages (authorization revision).

## 16.0.12

- 2026-10-17: ⚠️ fixed rate limiter behind reverse proxies, where all the clients appeared to have the same IP address (see the _Server Settings_ section in the README):
  - forwarded headers (`X-Forwarded-For`, `X-Forwarded-Proto`) are now honored only from trusted proxies: localhost, plus those listed in the new `ForwardedHeaders:KnownProxies` (IPs) and `ForwardedHeaders:KnownNetworks` (CIDR) settings. **Breaking**: previously any sender was trusted; to restore this behavior, set `ForwardedHeaders:TrustAllProxies` to `true` (only if the API port is not publicly reachable). Also added `ForwardedHeaders:ForwardLimit`.
  - added `ServiceConfigurator.UseForwardedHeaders` and `ServiceConfigurator.UseRateLimiter` to `Cadmus.Api.Config`. API projects should use them in `Program.cs` and call `UseRateLimiter` **after** `UseAuthentication`, so that authenticated users are limited by their name rather than by their IP address (previously the rate limiter came first, so all clients were limited by IP).
  - rate limit partition keys are now prefixed (`user:` or `ip:`), and IPv4-mapped IPv6 addresses are normalized; the key is logged at debug level only.
  - rejected requests get a `Retry-After` header and JSON content type, and the rate limit email notification is throttled (at most once every 30 minutes).

## 16.0.11

- 2026-10-16: updated packages (taxonomies store v2, CLI auth fixing runtime issues in tool).

## 16.0.9

- 2026-10-15:
  - updated packages.
  - 🆕 added `ItemIdEntrySetExporter` (`it.vedph.entry-set-exporter.cadmus.item-id`) to `Cadmus.Import.Proteus`, dumping the item IDs, titles, metadata part ID and `eid` metadata values of imported items into a JSON file, for multi-pass imports. `Cadmus.Import.Proteus` now depends on `Cadmus.General.Parts`.
  - 🆕 added `ExportedItemIdSet` to load the output of `ItemIdEntrySetExporter` and look up items by `eid` or item ID.

## 16.0.8

- 2026-10-13: updated packages.
- 2026-09-30: handle `*` in CORS implementations.

## 16.0.7

- 2026-09-25: 🆕 added repository `ImportItem` and `ExportItem` and the corresponding API controller methods to upload and download an item. This can be used to export a single item from the editor, and later import it into another or the same database with the same schema. The exported item is a JSON file with the following structure:

```json
{
  "item": { ... },
  "parts": [ ... ]
}
```

When importing into a database an item with the same ID cannot exist. So we are always adding new item and parts. If the item exists in history only, the imported item and its part IDs are regenerated to avoid conflicts in the history. If it exists in the items collection, the import fails.

## 16.0.6

- 2026-09-22:
  - updated packages.
  - migrated to MTP test platform (<https://learn.microsoft.com/en-us/dotnet/core/testing/migrating-vstest-microsoft-testing-platform>).

## 16.0.5

- 2026-09-15:
  - 🆕 added `TaxoStore` `import-store` command to CLI tool.
  - updated packages.

## 16.0.4

- 2026-09-11: updated packages (accepting NPOI license).

## 16.0.3

- 2026-09-04: more tests for JSON exporter.
- 2026-09-03: updated packages.
- 2026-09-02: complete implementation of `JsonExporter`.
- 2026-09-01: Added `MongoThesaurusFluidFilter`.

## 16.0.2

- 2026-08-30: updated packages.
- 2026-08-20: updated packages (incorporating Proteus v14). This affected `Cadmus.Export` and `Proteus.Rendering` which required some refactoring for filters.
- 2026-08-16: updated packages.
- 2026-08-05:
  - merged `cadmus-mig` into `cadmus-tool`.
  - completed `JsonExporter` factory infrastructure.
- 2026-08-04: further mapping generalization:
  - `GraphSource` renamed into `MapperSource` and moved into `Cadmus.Export`.
  - ⚠️ moved all mapping components to `Cadmus.Export` under a new `Mapping` namespace, adjusting them accordingly.
  - added `Cadmus.Codicology.Mapping` project from `Cadmus.Codicology` to include the correponding mapping macro in this solution.
  - added `JsonExporter` and its dependencies to export Cadmus items into transformed JSON.

## 16.0.0

- 2026-07-30: ⚠️ generalized some features of the `Cadmus.Graph` project's mapping components to reuse them in a slightly different context. `JsonNodeMapper` was used to build RDF nodes and triples from a JSON object and relies on `NodeMapping`'s. This represented the mapping of a single node in the tree of properties which underlies a JSON object. This node was selected via JMESPath for maximum flexibility; and `NodeMapping`s could be nested as they reflected the nesting of properties in a JSON object. The whole select-and-process logic in mapper and mappings has been generalized, decoupling it from the specific RDF output. To this end, a new abstract class was created to represent the mapping model and logic, completely decoupled from the specific output one wants to emit for each processed node. Then, a `GraphNodeMapping` was derived from it, adding the output generation part specific to RDF graph.

This preserved the whole functionality of the Graph projects intact, while splitting it into more components. The plan is then to reuse the same node mapping + node mapper model and logic to transform a source JSON object into another JSON object with a different schema. We will have a tree of node mappings with their JMES select expressions, and then use them to generate pieces of JSON code to be finally merged into a single JSON root object representing the complete output of the transformation. Fluid will provide templates for the transformation of each selected node. This means implementing a new `JsonNodeMapping` derived from this new abstract `NodeMapping` and add it properties and logic for outputting JSON via Fluid, like a `Template` property for its Fluid template, and a `TargetProperty` for the name of the property of the root JSON object working as a target slot in the target root JSON object. In the end, applying all these mappings in their cascading order will generate a full JSON object instead of an RDF graph.

While I could just use a single template to transform the whole source document at once, this approach is better because:

- it allows to leverage the full selection power of JMESPath. Fluid (https://github.com/sebastienros/fluid) is not specifically targeted to a JSON source.
- it allows a modular approach to the transformation, node by node composing a final result, rather than all at once.
- the tree of mappings fits the tree of properties of a JSON document.

Changes:

- `Cadmus.Graph`/`NodeMapping.cs` — now abstract; dropped `Output`, added abstract `Clone()` and a `CopyTo`/`AppendExtra` hook for subclasses.
- new `GraphNodeMapping.cs` — concrete, adds `Output`.
- `Cadmus.Graph`/`JsonNodeMapper.cs` — now the abstract select-and-process engine.
- new `JsonGraphNodeMapper.cs` — concrete RDF mapper (AddNodes/AddTriples/SID-mandatory check), carries the [Tag("node-mapper.json")] attribute that was on the old class.
- new `NodeMappingJsonConverter.cs` — System.Text.Json can't deserialize into an abstract type on its own (needed once Children became IList<NodeMapping>); this converter is attached via [JsonConverter(...)] on NodeMapping itself, so no call site had to change its serializer options.
- every consumer updated to the new names: Cadmus.Graph.Ef (EfMapping, EfGraphRepository), Cadmus.GraphStudio.Api, Cadmus.Api/WalkerDemoGraphRepository, cadmus-tool graph commands, and all Cadmus.Graph* test projects.

- 2026-07-28:
  - more documentation, code modernization and full code revision for `Cadmus.Graph*` projects.
  - more tests for `Cadmus.Graph*` projects.

## 15.0.1

- 2026-07-24:
  - added options to `CadmusEntrySetContextPatcher`.
  - updated packages.

## 15.0.0

- 2026-07-21:
  - updated packages and reviewed code using `TextRange` which changed from `struct` to `record`.
  - added `<PackageReference Include="Microsoft.SourceLink.GitHub" PrivateAssets="All" />` to all library projects.
  - ⚠️ commented out `MspOperation` and related code, and fixed orthography layer seeder which was still using it.
- 2026-07-13: configured `Cadmus.Api` demo for taxonomies store.

## 14.0.2

- 2026-07-12:
  - added account management commands to cadmus-tool.
  - added CI workflow for cadmus-tool.
  - updated packages.

## 14.0.2

- 2026-07-05: replaced old reference to Fusi.Tools.Config namespace with Fusi.Tools.Configuration in `TagAttributeToTypeMap`.`GetTag`.
- 2026-07-04: 🆕 added item metadata builders feature with its endpoint `api/items/{id}/metadata`. These are components which can be configured from the API profile to generate title and/or description of a given item from its parts. ⚠️ You need to add this code to your API `Program`.`ConfigureAppServices`:

```cs
// metadata builder factory provider
services.AddSingleton<IItemMetadataBuilderFactoryProvider>(_ =>
    new StandardItemMetadataBuilderFactoryProvider(
        config.GetConnectionString("Default")!));
```

To use this feature, configure builders in your `seed-profile.json`: for each builder specify its ID (equal to its tag attribute) and key(s) with the item's facet ID(s) it targets (separated by space) like in this example:

```json
{
  "metadataBuilders": [
    {
      "id": "item-metadata-builder.eid",
      "keys": "facet1 facet2"
    }
  ]
}
```

## 14.0.0

- 2026-07-03:
  - renamed `CadmusApi` to `Cadmus.Api`.
  - Docker images.
- 2026-07-01: initial commit.
