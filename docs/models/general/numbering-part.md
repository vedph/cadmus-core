# Numbering Part

The position of an item in the context of its sibling items, with an optional arbitrarily defined number label.

>⚠️ This model has no corresponding editor in the frontend.

🔑 `it.vedph.numbering`

- `number` (`string`): the "number" assigned to the item: any arbitrary alphanumeric string (e.g. `A.1.II.`).
- `ordinal` (`int`): the ordinal number of the item among its siblings.
- `tag` (`string`): the tag, used to provide several different numberings to the same sequence of items.
