# Physical State

The physical preservation state of some object.

- `type`\* (`string`): the state type (e.g. bad, good, excellent, etc.).
- `features` (`string[]`): the features attached to the description of the state.
- `date` (`DateOnly`): the date of the last check.
- `reporter`\* (`string`): the name or other identifier of the reporter who last checked the state.
- `note` (`string`): a generic note.
