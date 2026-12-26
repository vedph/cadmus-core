# Flags Part

A set of generic binary features (flags), possibly having a note for each flag.

🔑 `it.vedph.flags`

- `flags`\* (`string[]`): the IDs of the flags which are set.
- `notes` (`Dictionary<string, string>`): the notes, keyed by flag ID.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `flags`: 📚 `flags`

## Settings

Optional editor settings, under key `it.vedph.flags` (or `it.vedph.flags_ROLE` for a part with role `ROLE`):

- `definitions`: the definitions of the notes.

For each flag you want to be optionally annotated, add a definition having as `key` the flag's thesaurus entry ID, plus the details about its note: `label`, `markdown` (true for Markdown, false for plain text), `required`, and `maxLength`. Without settings, no notes are available. For instance:

```json
{
  "settings": {
    "it.vedph.flags": {
      "definitions": [
        {
          "key": "alpha",
          "label": "alpha",
          "markdown": true,
          "maxLength": 100
        },
        {
          "key": "beta",
          "label": "beta",
          "maxLength": 100
        }
      ]
    }
  }
}
```
