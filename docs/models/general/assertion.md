# Assertion

An assertion connected to some statement, qualifying its level of certainty and optionally providing documental references supporting it.

- `tag` (`string`): an arbitrary value used to classify or group assertions.
- `rank`\* (`short`): the assertion's rank: 0=undefined, 1-N=a rank where the higher the number, the less probable the assertion.
- `references` (🧱 [`DocReference[]`](doc-reference.md)): the documental references supporting the assertion.
- `note` (`string`): a short note.
