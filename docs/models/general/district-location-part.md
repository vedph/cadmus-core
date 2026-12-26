# District Location Part

A single place name, defined by a hierarchy of districts, like e.g. province, city, and location. Each component can draw its value from a closed list, or allow free text.

🔑 `it.vedph.district-location`

- `place`\* (🧱 [`ProperName`](proper-name.md)): the place name. Each of its pieces is a component of the hierarchy.
- `note` (`string`): a note about the place.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `place.language`: 📚 `district-name-lang-entries`
- `place.pieces.type`: 📚 `district-name-piece-types`
- `place.pieces.value`: 📚 `district-name-piece-types`

### Levels

The levels of the hierarchy are provided by the `district-name-piece-types` thesaurus (required), where each component is defined by a simple ID with any number of children entries, each with a composite ID, e.g.:

```json
{
  "id": "district-name-piece-types@en",
  "entries": [
    { "id": "p*", "value": "provincia" },
    { "id": "c*", "value": "città" },
    { "id": "a*", "value": "area" },
    { "id": "a.cr", "value": "Cannareggio" },
    { "id": "a.cs", "value": "Castello" },
    { "id": "a.dd", "value": "Dorsoduro" },
    { "id": "a.sm", "value": "San Marco" },
    { "id": "a.sp", "value": "San Polo" },
    { "id": "a.sc", "value": "Santa Croce" },
    { "id": "l*", "value": "località" },
    { "id": "s*", "value": "struttura" },
    { "id": "_order", "value": "p c a l s" }
  ]
}
```

Here:

- the asterisk suffix means a parent entry. A parent without children (like `c*`) allows for free text.
- the ID of a child entry is the parent entry ID without the asterisk, plus dot and another ID, like `a.cr`.
- the `_order` entry defines the hierarchical order of components.
