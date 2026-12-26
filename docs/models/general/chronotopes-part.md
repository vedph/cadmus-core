# Chronotopes Part

A set of place/time indications with optional assertions and documental references.

🔑 `it.vedph.chronotopes`

- `chronotopes`\* (🧱 [`AssertedChronotope[]`](asserted-chronotope.md)): the chronotopes.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `chronotopes.place.tag`: 📚 `chronotope-place-tags`
- `chronotopes.place.assertion.tag`: 📚 `chronotope-assertion-tags`
- `chronotopes.place.assertion.references.type`: 📚 `doc-reference-types`
- `chronotopes.place.assertion.references.tag`: 📚 `doc-reference-tags`
- `chronotopes.date.tag`: 📚 `chronotope-place-tags`
- `chronotopes.date.assertion.tag`: 📚 `chronotope-assertion-tags`
- `chronotopes.date.assertion.references.type`: 📚 `doc-reference-types`
- `chronotopes.date.assertion.references.tag`: 📚 `doc-reference-tags`

## Settings

Optional editor settings, under key `it.vedph.chronotopes` (or `it.vedph.chronotopes_ROLE` for a part with role `ROLE`):

- `placeLookupServiceId` (`string`): the ID of the lookup service used to pick places. If not specified, the place is freely typed.
- `lookupProviderOptions`: options for the lookup providers.
