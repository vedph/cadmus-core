# Historical Events Part

Generic historical events.

🔑 `it.vedph.historical-events`

- `events`\* (🧱 [`HistoricalEvent[]`](historical-event.md)): the events.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `events.type`: 📚 `event-types`
- `events.tag`: 📚 `event-tags`
- `events.chronotopes.place.tag`: 📚 `chronotope-tags`
- `events.chronotopes.place.assertion.tag`: 📚 `assertion-tags`
- `events.chronotopes.place.assertion.references.type`: 📚 `doc-reference-types`
- `events.chronotopes.place.assertion.references.tag`: 📚 `doc-reference-tags`
- `events.chronotopes.date.tag`: 📚 `chronotope-tags`
- `events.chronotopes.date.assertion.tag`: 📚 `assertion-tags`
- `events.chronotopes.date.assertion.references.type`: 📚 `doc-reference-types`
- `events.chronotopes.date.assertion.references.tag`: 📚 `doc-reference-tags`
- `events.assertion.tag`: 📚 `assertion-tags`
- `events.assertion.references.type`: 📚 `doc-reference-types`
- `events.assertion.references.tag`: 📚 `doc-reference-tags`
- `events.relatedEntities.relation`: 📚 `event-relations`
- `events.relatedEntities.id.scope`: 📚 `pin-link-scopes`
- `events.relatedEntities.id.tag`: 📚 `pin-link-tags`
- `events.relatedEntities.id.features`: 📚 `asserted-id-features`
- `events.relatedEntities.id.assertion.tag`: 📚 `assertion-tags`
- `events.relatedEntities.id.assertion.references.type`: 📚 `doc-reference-types`
- `events.relatedEntities.id.assertion.references.tag`: 📚 `doc-reference-tags`

`event-types` and `asserted-id-features` can be hierarchical.

## Settings

Optional editor settings, under key `it.vedph.historical-events` (or `it.vedph.historical-events_ROLE` for a part with role `ROLE`):

- `eventType`: how to pick the event `type`. By default, it is picked from `event-types`, displayed as a tree.
- `relation`: how to pick the `relation` of related entities. By default, it is picked from `event-relations`, displayed as a list.
- `relationFilter`: how to filter relations according to the event type, when they are picked from a thesaurus:
  - `mode` (`string`): `prefix` (default) or `none`. With `prefix`, only the relations whose ID starts with the event type ID are available: e.g. `person:birth:` for type `person.birth`.
  - `typeSeparator` (`string`): the separator in type IDs (default `.`).
  - `relationSeparator` (`string`): the separator in relation IDs (default `:`).
  - `tailCut` (`int`): the number of portions to cut from the end of the type ID when building the prefix (default 0).
  - `parentSuffix` (`string`): the last portion of the type IDs which represent parent entries, always cut (default `-`).
  - `fallbackToAll` (`boolean`): true to make all the relations available when none matches (default false).

Both `eventType` and `relation` have these properties:

- `mode` (`string`): `thesaurus` (default), `taxonomy`, or `unbound` (free text).
- `source` (`string`): the thesaurus or taxonomy tree ID. In `thesaurus` mode, this overrides the default thesaurus.
- `thesaurusView` (`string`): `auto`, `flat`, or `tree`.
- `hasTopNodeFilter`, `canEditNode`, `canAddNode`, `canDeleteNode` (`boolean`): options for the `taxonomy` mode.

When a part with a role has no settings for that role, the settings without role are used.

>⚠️ In versions before 5, the `id` of a related entity was of type `string`.
