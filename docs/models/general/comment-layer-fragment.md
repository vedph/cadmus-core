# Comment Layer Fragment

A generic comment attached to some text.

🔑 `fr.it.vedph.comment`

Inherits all the properties of 🧱 [`Comment`](comment.md), and adds:

- `location`\* (`string`): the location of the fragment in the base text, e.g. `1.2` for the second token of the first line in token-based coordinates.

## Thesauri

- `tag`: 📚 `comment-tags`
- `references.type`: 📚 `doc-reference-types`
- `references.tag`: 📚 `doc-reference-tags`
- `links.scope`: 📚 `comment-id-scopes`
- `links.tag`: 📚 `comment-id-tags`
- `links.assertion.tag`: 📚 `assertion-tags`
- `links.assertion.references.type`: 📚 `doc-reference-types`
- `links.assertion.references.tag`: 📚 `doc-reference-tags`
- `categories`: 📚 `comment-categories`
- `keywords.language`: 📚 `comment-keyword-languages`
- `keywords.indexId`: 📚 `comment-keyword-indexes`
- `keywords.tag`: 📚 `comment-keyword-tags`

## Settings

Optional editor settings, under key `it.vedph.comment` (or `it.vedph.comment_ROLE` for a part with role `ROLE`):

- `lookupProviderOptions`: options for the lookup providers.
