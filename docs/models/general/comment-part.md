# Comment Part

A general purpose free text comment with some attached metadata.

🔑 `it.vedph.comment`

- `tag` (`string`): an arbitrary value used to classify or group comments.
- `text`\* (`string`): the text, usually Markdown.
- `references` (🧱 [`DocReference[]`](doc-reference.md)): the documental references related to the comment.
- `links` (🧱 [`AssertedCompositeId[]`](asserted-composite-id.md)): the links associated to the comment.
- `categories` (`string[]`): the categories.
- `keywords` (🧱 [`IndexKeyword[]`](index-keyword.md)): the keywords.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `tag`: 📚 `comment-tags`
- `references.type`: 📚 `doc-reference-types`
- `references.tag`: 📚 `doc-reference-tags`
- `links.scope`: 📚 `comment-id-scopes`
- `links.tag`: 📚 `comment-id-tags`
- `links.features`: 📚 `asserted-id-features`
- `links.assertion.tag`: 📚 `assertion-tags`
- `links.assertion.references.type`: 📚 `doc-reference-types`
- `links.assertion.references.tag`: 📚 `doc-reference-tags`
- `categories`: 📚 `comment-categories`
- `keywords.language`: 📚 `comment-keyword-languages`
- `keywords.indexId`: 📚 `comment-keyword-indexes`
- `keywords.tag`: 📚 `comment-keyword-tags`

`asserted-id-features` can be hierarchical.

## Settings

Optional editor settings, under key `it.vedph.comment` (or `it.vedph.comment_ROLE` for a part with role `ROLE`):

- `lookupProviderOptions`: options for the lookup providers.

>⚠️ In versions before 5, `links` was `externalIds` of type `AssertedId[]`.
