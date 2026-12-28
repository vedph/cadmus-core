# Historical Date

A historical date, representing either a point or a range on the timeline. When `b` is missing, the date is a point. When `b` is present, the date is a range; if either point is undefined, the range is a _terminus ante_ (only `b` is defined) or a _terminus post_ (only `a` is defined).

This model is defined in the external `Fusi.Antiquity` library, whose README describes the syntax of the text representing a date.

>For this model you can refer to this [conceptual overview](https://cadmus.fusi-soft.com/docs/data-architecture).

- `a`\* (🧱 [`Datation`](datation.md)): the single point, or the first point of a range.
- `b` (🧱 [`Datation`](datation.md)): the second point of a range.
