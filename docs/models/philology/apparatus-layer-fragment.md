# Apparatus Layer Fragment

A generic critical apparatus.

🔑 `fr.it.vedph.apparatus`

- `location`\* (`string`): the location of the fragment in the base text, e.g. `1.2` for the second token of the first line in token-based coordinates.
- `tag` (`string`): an arbitrary value used to classify the fragment, e.g. "margin", "interlinear", etc. This can be overridden by the tags of its entries.
- `entries`\* (🧱 [`ApparatusEntry[]`](apparatus-entry.md)): the entries.

## Thesauri

- `tag`: 📚 `!apparatus-tags`
- `entries.tag`: 📚 `!apparatus-tags`
- `entries.witnesses.value`: 📚 `apparatus-witnesses`
- `entries.authors.value`: 📚 `apparatus-authors`
- `entries.authors.tag`: 📚 `!apparatus-author-tags`
- 📚 `!author-works`: a hierarchical list of authors and works, shown as an additional aid for `entries.authors`. Picking a work copies its ID to the clipboard.

The `!` prefix is not part of the thesaurus ID: it means that the thesaurus is never scoped. All the other IDs get the thesaurus scope of the layer part, if any: e.g. with scope `lucr`, `apparatus-witnesses` becomes `apparatus-witnesses.lucr`.
