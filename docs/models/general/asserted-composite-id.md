# Asserted Composite ID

An identifier, either internal (based on pins) or external, with an optional assertion.

- `target`\* (🧱 [`PinTarget`](pin-target.md)): the target of the link.
- `scope` (`string`): the scope of the ID.
- `tag` (`string`): an arbitrary value used to classify or group IDs.
- `features` (`string[]`): the features connoting the type of the link.
- `note` (`string`): a generic note about the link.
- `assertion` (🧱 [`Assertion`](assertion.md)): the assertion about the link.
