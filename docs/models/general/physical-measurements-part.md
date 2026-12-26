# Physical Measurements Part

A list of physical measurements.

🔑 `it.vedph.physical-measurements`

- `measurements`\* (🧱 [`PhysicalMeasurement[]`](physical-measurement.md)): the measurements.

## Thesauri

🎭 This editor supports role-dependent thesauri.

- `measurements.name`: 📚 `physical-size-set-names`
- `measurements.tag`: 📚 `physical-size-dim-tags`
- `measurements.unit`: 📚 `physical-size-units`

## Settings

Optional editor settings, under key `it.vedph.physical-measurements` (or `it.vedph.physical-measurements_ROLE` for a part with role `ROLE`):

- `formulas`: an object where each key is the name of a formula calculated from the measurements, and each value is an object with these properties:
  - `expression`\* (`string`): the expression, using measurement names prefixed by `$`, e.g. `($width + $height) / 2`. The formula is evaluated only when all its variables are present among the measurements.
  - `minIntDigits` (`int`): the minimum number of integer digits to display.
  - `maxDecDigits` (`int`): the maximum number of decimal digits to display.
  - `intervals` (`object[]`): named intervals for the result, each with `min`, `max` (both optional and inclusive), and `name`.
