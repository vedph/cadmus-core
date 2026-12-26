# Tiled Text Part

A general purpose text laid out in 2 dimensions: it has any number of rows, each having any number of tiles. Every tile represents an arbitrarily delimited portion of the text, and has any number of keyed data, including the text itself. This can be used as the base text for [`TiledTextLayerPart`](tiled-text-layer-part.md).

🔑 `it.vedph.tiled-text`

- `citation` (`string`): an arbitrary string used to virtually connect several text parts belonging to a bigger unit.
- `rows`\* (🧱 [`TextTileRow[]`](text-tile-row.md)): the rows.
