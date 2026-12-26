# Proper Name

A generic proper name, composed of pieces.

- `language`\* (`string`): the language, usually an ISO 639-3 identifier.
- `tag` (`string`): an arbitrary value used to group several names, e.g. when a person has more than one.
- `pieces`\* (🧱 [`ProperNamePiece[]`](proper-name-piece.md)): the pieces of the name, in their conventional order. The same type can be used by more than one piece: for instance, a person might have 2 first names.
