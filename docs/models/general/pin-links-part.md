# Pin Links Part

Links based on data pins. This part is used to collect any number of pin-based dynamic lookup references, so that you can easily connect an item to one or more items via pins targeting any of its parts.

🔑 `it.vedph.pin-links`

- `links`\* (🧱 [`AssertedCompositeId[]`](asserted-composite-id.md)): the links.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `links.scope`: 📚 `pin-link-scopes`
- `links.tag`: 📚 `pin-link-tags`
- `links.features`: 📚 `asserted-id-features`
- `links.assertion.tag`: 📚 `pin-link-assertion-tags`
- `links.assertion.references.type`: 📚 `pin-link-docref-types`
- `links.assertion.references.tag`: 📚 `pin-link-docref-tags`

`asserted-id-features` can be hierarchical.

## Settings

Optional editor settings, under key `it.vedph.pin-links` (or `it.vedph.pin-links_ROLE` for a part with role `ROLE`):

- `lookupProviderOptions`: options for the lookup providers.

>⚠️ In versions before 5, `links` was of type `AssertedId[]`.
