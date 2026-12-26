# Metrics Layer Fragment

Metrics fragment, marking the text as part of a metrical verse.

>⚠️ This model has no corresponding editor in the frontend.

>⚠️ The tag is spelled `vepdh` (rather than `vedph`) in the code, so this is the actual type ID of the fragment.

🔑 `fr.it.vepdh.metrics`

- `location`\* (`string`): the location of the fragment in the base text, e.g. `1.2` for the second token of the first line in token-based coordinates.
- `metre` (`string`): the metre (e.g. `3ia` for iambic trimeter).
- `number` (`string`): the number for the portion of the base text the fragment refers to: either a simple verse number like `1`, or a more structured one like `11.3` (e.g. for strophe 11, line 3). It should follow a convention which allows sorting fragments by it, treated as a raw string.
- `isImperfect` (`boolean`): true if the verse is imperfectly or incompletely implemented.
- `note` (`string`): a note about the verse.
