# Pin Links Layer Fragment

Links from some text to any items via the data pins of their parts.

🔑 `fr.it.vedph.pin-links`

- `location`\* (`string`): the location of the fragment in the base text, e.g. `1.2` for the second token of the first line in token-based coordinates.
- `links`\* (🧱 [`AssertedCompositeId[]`](asserted-composite-id.md)): the links.

## Thesauri

- `links.scope`: 📚 `pin-link-scopes`
- `links.tag`: 📚 `pin-link-tags`
- `links.features`: 📚 `asserted-id-features`
- `links.assertion.tag`: 📚 `pin-link-assertion-tags`
- `links.assertion.references.type`: 📚 `pin-link-docref-types`
- `links.assertion.references.tag`: 📚 `pin-link-docref-tags`

`asserted-id-features` can be hierarchical.

## Settings

Optional editor settings, under key `fr.it.vedph.pin-links` (or `fr.it.vedph.pin-links_ROLE` for a part with role `ROLE`):

- `lookupProviderOptions`: options for the lookup providers.

>⚠️ In versions before 5, `links` was of type `AssertedId[]`.
