# RiseOn.Serializables

## Contents

- [Overview](#overview)
- [Requirements](#requirements)
- [Installation](#installation)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [Development](#development)
- [License](#license)

## Overview

`com.riseon.serializables` provides Unity-serializable wrappers and Odin drawers for enum maps, interface object references, managed references with type selection, type identities, timestamps and nullable inherited overrides.

## Requirements

- Unity 6000.3.
- Odin Inspector installed in the project.
- `com.riseon.utils` 6.1.3.
- Optional `com.unity.nuget.newtonsoft-json` 3.2.2 for the JSON converters.

## Installation

<!-- riseon:self-install -->
"com.riseon.serializables": "3.0.2"
Install from `https://github.com/riseongamestudio/Serializables.git` or copy the package folder into `Packages/com.riseon.serializables` with `file:com.riseon.serializables`; Unity resolves the declared dependencies.
<!-- /riseon:self-install -->

Install Odin Inspector before opening the package in the Unity Editor. Unity resolves the declared UPM dependencies.

## Quick start

Add this component and assign its type and object fields in the Inspector:

```csharp
using RiseOn.Serializables;
using UnityEngine;

public interface IReferenceTarget { }

public sealed class ReferenceTarget : MonoBehaviour, IReferenceTarget { }

public sealed class ReferenceExample : MonoBehaviour {
    [SerializeField] private SerType type;
    [SerializeField] private SerObject<IReferenceTarget> reference;
}
```

The drawers provide the type and object selection UI while preserving the wrapper's serialized value.

## Components

- [Runtime](Runtime/README.md): wrapper values and their Unity and JSON serialization contracts.
- [EnumMap](Runtime/EnumMap/README.md), [SerMoment](Runtime/SerMoment/README.md), [SerNullable](Runtime/SerNullable/README.md), [SerObject](Runtime/SerObject/README.md), [SerRef](Runtime/SerRef/README.md) and [SerType](Runtime/SerType/README.md): component-specific behavior.

`EnumMap<TKey,TValue>` maps enum keys to saved values and resolves enum edits by name, then by underlying value. `SerObject<T>` and `ListSerObject<T>` store Unity object references through interfaces. `SerRef<T>` and `ListSerRef<T>` store managed references with a type picker. `SerType` stores exact type identity, `SerMoment` stores UTC Unix milliseconds, and `SerNullable<T>` supports inherited overrides.

Pack-owned pickers use Utils `ChoiceSearchWindow`; standard Odin menus and Undo behavior remain available. Missing `SerType` identities are retained until explicitly replaced. Values of constructed types saved in the 3.0.1 format are not read in 3.0.2; no compatibility shim is provided.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## Development

Use the commands in `CONTRIBUTING.md`. The package never reflects over Unity, Odin or Utils internals.

## License

See [LICENSE.md](LICENSE.md).
