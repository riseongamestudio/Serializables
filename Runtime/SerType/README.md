# SerType

[Runtime guide](../README.md)

`SerType` stores a type identity and resolves it through `Type`. `IsMissing` distinguishes an unresolved stored identity from an empty selection. A missing identity is retained until the user replaces it.

The Inspector type picker uses the required contract and the current Player assembly graph. Constructed type identities use the 3.0.2 format; values of constructed types saved in the 3.0.1 format are not read, and no compatibility shim is provided.
