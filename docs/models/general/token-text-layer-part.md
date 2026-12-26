# Token Text Layer Part

A layer of fragments linked to the base text in a [`TokenTextPart`](token-text-part.md), using token-based coordinates (line number and token number). The role ID of the part is equal to the type ID of its fragments (e.g. `fr.it.vedph.comment`).

🔑 `it.vedph.token-text-layer`

- `fragments` (🧱 [`ITextLayerFragment[]`](i-text-layer-fragment.md)): the fragments. All the fragments in a layer part are of the same type.

The part itself uses no thesauri: these depend on the type of its fragments.
