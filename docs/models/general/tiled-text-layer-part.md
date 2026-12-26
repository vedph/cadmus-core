# Tiled Text Layer Part

A layer of fragments linked to the base text in a [`TiledTextPart`](tiled-text-part.md), using tile-based coordinates (row number and tile number). The role ID of the part is equal to the type ID of its fragments (e.g. `fr.it.vedph.comment`).

🔑 `it.vedph.tiled-text-layer`

- `fragments` (🧱 [`ITextLayerFragment[]`](i-text-layer-fragment.md)): the fragments. All the fragments in a layer part are of the same type.

The part itself uses no thesauri: these depend on the type of its fragments.
