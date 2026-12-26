# Edit Operation

An operation in the transformation of a source form into a target form. This is the base class of several operations, each with its own type. In [`OrthographyLayerFragment`](orthography-layer-fragment.md) operations are not stored as objects, but as strings in the DSL described below.

This model is defined in the `Cadmus.Philology.Tools` library.

- `type`\* (`OperationType`): the operation type: `Delete`, `InsertBefore`, `InsertAfter`, `Replace`, `MoveBefore`, `MoveAfter`, `Swap`. This is defined by the derived class.
- `inputText` (`string`): the input text for the operation.
- `at`\* (`int`): the start position (1-based).
- `run` (`int`): the length of the text affected by the operation, starting from `at`. Default is 1.
- `note` (`string`): a generic note.
- `tags` (`string[]`): the tags.

Additional properties by type:

- `InsertBefore`, `InsertAfter`:
  - `text` (`string`): the text to insert.
- `Replace`:
  - `replacementText` (`string`): the replacement text.
- `MoveBefore`, `MoveAfter`:
  - `to` (`int`): the target position (1-based).
- `Swap`:
  - `at2` (`int`): the start position of the second text.
  - `run2` (`int`): the length of the second text. Default is 1.
  - `inputText2` (`string`): the second input text.

## DSL

| type           | syntax             | example         |
| -------------- | ------------------ | --------------- |
| `Delete`       | `"in"@AxR!`        | `"b"@1!`        |
| `InsertBefore` | `@A+="text"`       | `@1+="h"`       |
| `InsertAfter`  | `@A=+"text"`       | `@2=+"s"`       |
| `Replace`      | `"in"@AxR="text"`  | `"b"@1="v"`     |
| `MoveBefore`   | `"in"@AxR>@T`      | `"x"@3>@1`      |
| `MoveAfter`    | `"in"@AxR->@T`     | `"x"@1->@3`     |
| `Swap`         | `"in"@AxR<>"in2"@A2xR2` | `"a"@1<>"b"@3` |

Here `A` is the start position and `R` the length. The input text is optional, and `xR` can be omitted when the length is 1. Any operation can be followed by its tags, between square brackets and separated by spaces, and by its note, between braces: e.g. `"b"@1="v" [phonology] {betacism}`.
