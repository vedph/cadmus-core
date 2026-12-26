# Bib Entry

A bibliographic entry.

- `key` (`string`): a human-friendly key used to reference the entry, e.g. `Rossi 1963`. The criteria for building it are up to the consumer.
- `typeId`\* (`string`): the type of the entry and its container: e.g. book, journal article, book article, proceedings article, journal review, ebook, site, magazine, newspaper, tweet, TV series, etc.
- `tag` (`string`): an arbitrary value used to classify or group entries.
- `authors`\* (🧱 [`BibAuthor[]`](bib-author.md)): the authors, in their desired order.
- `title`\* (`string`): the title. As per MLA, the title of a tweet is its full content.
- `language` (`string`): the primary language of the entry, usually an ISO 639-3 code.
- `container` (`string`): the container: a journal, a book, a collection of proceedings, etc.
- `contributors` (🧱 [`BibAuthor[]`](bib-author.md)): the contributors, in their desired order. They are typically associated with `container`, e.g. the editors of a book collecting several articles.
- `edition` (`short`): the edition number, or 0 if not specified.
- `number` (`string`): the alphanumeric number, e.g. of a journal's issue.
- `publisher` (`string`): the publisher's name.
- `yearPub` (`short`): the year of publication, or 0 if not specified.
- `placePub` (`string`): the place(s) of publication, separated by commas.
- `location` (`string`): the location identifier for the entry, e.g. a URL or a DOI.
- `accessDate` (`DateTime`): the last access date, typically used for web resources.
- `firstPage` (`short`): the first page number.
- `lastPage` (`short`): the last page number.
- `keywords` (🧱 [`Keyword[]`](keyword.md)): the keywords attached to the entry.
- `note` (`string`): a generic note.
