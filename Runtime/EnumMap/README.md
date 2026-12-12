# EnumMap

[Runtime guide](../README.md)

`EnumMap<TKey,TValue>` exposes the current enum keys as a read-only dictionary interface with a writable indexer. Serialized entries retain a key, its name and its value. Lookup resolves enum edits by exact name, then aliases, then underlying value when the old name is no longer current. A key with no saved entry reads default(TValue); its first write adds an entry.

Declare an EnumMap field and edit its values in the Odin Inspector. Optional JSON conversion is available with Newtonsoft.Json. Removing or renaming enum members can leave retained entries; the drawer's repair action reconciles the saved entries with the current enum.
