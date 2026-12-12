# SerMoment

[Runtime guide](../README.md)

`SerMoment` stores UTC Unix milliseconds with one-millisecond precision. `new SerMoment(DateTime)` converts Local to UTC and treats Unspecified as UTC; the DateTimeOffset constructor uses the represented instant. `Utc` and `ToDateTimeOffset()` expose the converted time. `default(SerMoment)` is the Unix epoch.

Arithmetic, comparison, formatting and parsing follow the wrapper's UTC contract. Values are limited to years 1 through 9999, and sub-millisecond precision is dropped.
