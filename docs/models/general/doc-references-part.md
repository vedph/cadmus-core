# Doc References Part

Short documental references.

🔑 `it.vedph.doc-references`

- `references`\* (🧱 [`DocReference[]`](doc-reference.md)): the references.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `references.type`: 📚 `doc-reference-types`
- `references.tag`: 📚 `doc-reference-tags`

## Settings

Optional editor settings, under key `it.vedph.doc-references` (or `it.vedph.doc-references_ROLE` for a part with role `ROLE`):

- `noLookup` (`boolean`): true to disable the lookup picker.
- `noCitation` (`boolean`): true to disable the citation picker.
- `defaultPicker` (`string`): the default picker, either `citation` or `lookup`.
