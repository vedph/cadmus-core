# Chronology Layer Fragment

A generic chronological indication attached to some text.

🔑 `fr.it.vedph.chronology`

- `location`\* (`string`): the location of the fragment in the base text, e.g. `1.2` for the second token of the first line in token-based coordinates.
- `tag` (`string`): an arbitrary value used to classify the indication (e.g. battle, treatise, etc.).
- `label` (`string`): the label (e.g. "battle of Marathon").
- `eventId` (`string`): an external event ID, used to connect the datation with a specific event in an external resource, e.g. an ontology.
- `date`\* (🧱 [`HistoricalDate`](historical-date.md)): the date.

## Thesauri

- `tag`: 📚 `chronology-tags`
