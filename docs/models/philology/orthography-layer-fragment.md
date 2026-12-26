# Orthography Layer Fragment

Any relevant deviation from a standard orthography.

🔑 `fr.it.vedph.orthography`

- `location`\* (`string`): the location of the fragment in the base text, e.g. `1.2` for the second token of the first line in token-based coordinates.
- `reference`\* (`string`): the reference form for the word linked to the fragment. If you are using standard orthography in the base text, this is the attested form; otherwise, it is the standard orthography form.
- `language` (`string`): the language of the form (a BCP 47 code or similar), when different from the main or default language.
- `tags` (`string[]`): the tags used to classify or group fragments.
- `note` (`string`): a generic note.
- `operations` (`string[]`): the operations describing the relationship between the reference form and the form in the base text. Each is a string representing an [`EditOperation`](edit-operation.md).
- `isTextTarget` (`boolean`): true if the base text is the target of operations; false if the reference form is the target. This determines the source and target forms used by operations.

## Thesauri

- `language`: 📚 `orthography-languages`
- `tags`: 📚 `orthography-tags`
- `operations.tags`: 📚 `orthography-op-tags`

`orthography-tags` and `orthography-op-tags` can be hierarchical. `operations.tags` refers to the tags inside the string representing each operation.

>⚠️ Before version 11.0.1, `isTextTarget` was not present and `reference` was named `standard`. Older versions used `MspOperation` rather than `EditOperation` for `operations`.
