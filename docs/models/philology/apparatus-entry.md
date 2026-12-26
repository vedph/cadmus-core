# Apparatus Entry

An entry of the critical apparatus.

- `type`\* (`ApparatusEntryType`): the entry type (stored as a number): 0=replacement, 1=addition before, 2=addition after, 3=note.
- `subrange` (`string`): the token-based sub-range of the base text this entry refers to: either a single ordinal number (1=first token of the reference text), or two ordinals separated by a dash (e.g. `1-2`). This is useful when several entries are linked to the same extent of text, but some of them refer only to a part of it.
- `tag` (`string`): an arbitrary value used to classify the entry, e.g. "margin", "interlinear", etc.
- `value` (`string`): the text of the variant. It can be empty for a deletion, and has no meaning when `type` is note.
- `normValue` (`string`): a normalization of `value`.
- `isAccepted` (`boolean`): true if the variant has been accepted. Only 1 variant can be accepted, and represents the lemma.
- `groupId` (`string`): an arbitrary string used to group two or more entries in the layer together.
- `witnesses` (🧱 [`AnnotatedValue[]`](annotated-value.md)): the witnesses of the variant.
- `authors` (🧱 [`LocAnnotatedValue[]`](loc-annotated-value.md)): the authors of the variant.
- `note` (`string`): a short note.
