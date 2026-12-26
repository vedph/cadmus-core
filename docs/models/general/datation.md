# Datation

A single datation point of a [`HistoricalDate`](historical-date.md).

This model is defined in the external `Fusi.Antiquity` library.

- `value`\* (`int`): the numeric value of the point, negative if BC. Its interpretation depends on other properties of the point: it may represent a year or a century, or a span between two consecutive Gregorian years.
- `isCentury` (`boolean`): true if `value` is a century number; false if it's a Gregorian year.
- `isSpan` (`boolean`): true if `value` is the first year of a pair of two consecutive years. This is used for calendars which span across two Gregorian years, e.g. 776/5 BC.
- `slide` (`int`): a positive "slide" delta to be added to `value` (default is 0, i.e. no slide). For instance, `value`=1230 and `slide`=10 means 1230-1240; this is not a range in the sense of `HistoricalDate` with its A and B points; it's just a relatively undetermined point, allowed to move between 1230 and 1240. This means that we can still have a range, like A=1230-1240 and B=1290. A slide is represented by the end year/century value prefixed by `:` in its parsable string. So, we can have strings like `1230:1240--1290` for range A=1230-1240 and B=1290, or even `1230:1240--1290:1295`; all combinations are possible. With negative (BC) values we have e.g. `810:805 BC` implying `slide`=5.
- `month` (`short`): the month number (1-12) or 0 if not specified.
- `day` (`short`): the day number (1-31) or 0 if not specified.
- `isApproximate` (`boolean`): true if the point is approximate ("about").
- `isDubious` (`boolean`): true if the point is dubious ("perhaps").
- `hint` (`string`): a short textual hint used to better explain or motivate the datation point.
