# Index Keyword

A keyword representing an entry in a traditional index. By convention, `value` can represent a hierarchy using dots: for instance, `Athens.history` is a 2-levels entry, where the first is `Athens` and the second `history`.

Inherits all the properties of 🧱 [`Keyword`](keyword.md), and adds:

- `indexId` (`string`): the index ID, used when there is more than a single index.
- `note` (`string`): a short note.
- `tag` (`string`): an arbitrary value used to classify or group keywords.
