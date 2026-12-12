# SerRef

[Runtime guide](../README.md)

`SerRef<T>` stores a managed value through Unity's SerializeReference mechanism and exposes it through `Value`; `IsNull` reports an empty value. `ListSerRef<T>` wraps a list of managed values. Equality compares reference identity.

The Odin type picker applies the field's contract, ReferenceTypePolicy and Player assembly membership. Pick a concrete serializable implementation with the required constructor. The optional Newtonsoft.Json converters are used only when that package is installed. Use [SerObject](../SerObject/README.md) for Unity object references.
