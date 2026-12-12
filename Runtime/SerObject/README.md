# SerObject

[Runtime guide](../README.md)

`SerObject<T>` stores a Unity object reference while exposing it as a class or interface contract through `Value`. The stored object must implement T. `IsNull` is true for a missing object or one that does not satisfy the contract. `ListSerObject<T>` provides the corresponding list wrapper.

Declare a public or serialized wrapper field on a MonoBehaviour or ScriptableObject, then assign it in the Inspector. The pack-owned object picker uses the field's contract; serialized storage remains a UnityEngine.Object reference rather than a managed reference. Use [SerRef](../SerRef/README.md) for managed values.
