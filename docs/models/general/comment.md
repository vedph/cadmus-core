# Comment

A generic free text comment. This is the base model of [`CommentLayerFragment`](comment-layer-fragment.md), and has the same data as [`CommentPart`](comment-part.md).

- `tag` (`string`): an arbitrary value used to classify or group comments.
- `text`\* (`string`): the text, usually Markdown.
- `references` (🧱 [`DocReference[]`](doc-reference.md)): the documental references related to the comment.
- `links` (🧱 [`AssertedCompositeId[]`](asserted-composite-id.md)): the links associated to the comment.
- `categories` (`string[]`): the categories.
- `keywords` (🧱 [`IndexKeyword[]`](index-keyword.md)): the keywords.
