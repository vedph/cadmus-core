# Hierarchy Part

A hierarchy among some items, connecting a parent item to any number of children items. The part targets the parent, and can also specify its coordinates in the hierarchy tree.

>⚠️ This model has no corresponding editor in the frontend.

🔑 `it.vedph.hierarchy`

- `parentId` (`string`): the ID of the parent item.
- `childrenIds` (`string[]`): the IDs of the children items.
- `y` (`int`): the depth level. Its exact value depends on the consumer code: for instance, 1 might be the root item, 2 its children, etc.
- `x` (`int`): the ordinal number (1-N) among siblings. Its exact value depends on the consumer code.
- `tag` (`string`): the tag: all the parts with the same tag belong to the same hierarchy.
