# Historical Event

A generic historical event.

- `eid`\* (`string`): the ID of the event.
- `type`\* (`string`): the type of the event.
- `tag` (`string`): an arbitrary value used to classify or group events.
- `chronotopes` (🧱 [`AssertedChronotope[]`](asserted-chronotope.md)): the places and/or dates of the event.
- `assertion` (🧱 [`Assertion`](assertion.md)): the assertion about the event.
- `description` (`string`): the description.
- `relatedEntities` (🧱 [`RelatedEntity[]`](related-entity.md)): the entities related to the event.
- `note` (`string`): a generic note.
