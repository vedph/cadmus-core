# Asserted Historical Dates Part

Asserted historical dates, each representing either a point or a range on the timeline, with an optional tag and assertion.

🔑 `it.vedph.asserted-historical-dates`

- `dates`\* (🧱 [`AssertedHistoricalDate[]`](asserted-historical-date.md)): the dates.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `dates.tag`: 📚 `asserted-historical-dates-tags`
- `dates.assertion.tag`: 📚 `assertion-tags`
- `dates.assertion.references.type`: 📚 `doc-reference-types`
- `dates.assertion.references.tag`: 📚 `doc-reference-tags`

## Settings

Optional editor settings, under key `it.vedph.asserted-historical-dates` (or `it.vedph.asserted-historical-dates_ROLE` for a part with role `ROLE`):

- `maxDateCount` (`int`): the maximum number of dates allowed. Default is unlimited.
