# Quotations Layer Fragment

One or more literary quotations corresponding to a specific portion of the text.

🔑 `fr.it.vedph.quotations`

- `location`\* (`string`): the location of the fragment in the base text, e.g. `1.2` for the second token of the first line in token-based coordinates.
- `entries`\* (🧱 [`QuotationEntry[]`](quotation-entry.md)): the quotations.

## Thesauri

- `entries.author`: 📚 `quotation-works`
- `entries.work`: 📚 `quotation-works`
- `entries.tag`: 📚 `quotation-tags`

The entries in `quotation-works` have IDs with 2 levels separated by a dot: the first is the author, and the second the work. For instance, `Verg.ecl` means author=`Verg` and work=`ecl`.
