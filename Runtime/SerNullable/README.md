# SerNullable

[Runtime guide](../README.md)

`SerNullable<T>` stores an optional override. `HasValue` selects whether the override is active; `Value` throws when it is inactive, while `GetValueOrDefault` accepts a fallback. A present reference override can explicitly contain null.

The Odin drawer supports inherited overrides and retains the disabled value for re-enabling. This wrapper does not make its own inheritance lookup at runtime; the caller supplies the fallback.
