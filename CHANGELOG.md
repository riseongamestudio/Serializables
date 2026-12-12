# Changelog

All notable changes to com.riseon.serializables are documented here.

## [3.0.2] - 2026-12-12

### Fixed
- SerType resolves exact assembly and type identities, including generic, array, byref and pointer shapes, without assembly-qualified string construction.
- Cache replacement is atomic and whole-record integrity checks cover every persisted field and cross-field invariant. Damaged records are rejected and rebuilt by the owning path.

### Dependencies
- Utils 6.1.3.

Values of constructed types saved in the 3.0.1 format are not read by 3.0.2. The owner decision is that no stored values exist, so 3.0.2 provides no compatibility shim.

## [3.0.1] - 2026-12-07

### Changed

- Reviewers run the two drawer migration cases in an off-screen EditorWindow, wait for layout to settle and click the center of the actual Migrate button rectangle; the full suite retains multi-selection, Undo/Redo and disk-reload checks.

- Developers read section 3.0.0 as released history when applying its JSON converter configuration instructions.

## [3.0.0] - 2026-12-07

### Changed

- Developers using Newtonsoft register `SerRefJsonConverter<TValue>` and `EnumMapJsonConverter<TMap, TKey, TValue>` in `JsonSerializerSettings.Converters` for both reading and writing; installing Newtonsoft no longer attaches converters automatically to SerRef/EnumMap. Supply a factory `() => new MyMap(...)` for each concrete map type; it must return a new, non-null instance of the exact TMap type. Derived classes need no parameterless constructor.

- When upgrading from 2.x, use the same converter settings everywhere JSON is saved or read to retain SerRef's bare-value representation and EnumMap's entry array; see each type's README examples. Unity data and JSON using converters remain unchanged. SerMoment still attaches its converter automatically.

- Maintainers run JsonTests when the Newtonsoft package is installed to check round trips, enum aliases/numbers, nulls, factories and malformed data; SerRef/map creation uses typed constructors instead of Activator or runtime constructor lookup.

- Developers install the minimum dependency verified with the pack: `com.riseon.utils` 5.1.1.

## [2.3.1] - 2026-12-05

### Fixed

- Drawer and linker maintainers use `nameof` so the compiler checks member names; serialized keys and existing data remain unchanged. Migration and type-selection helpers live in the Inspector drawing flow; tests activate the drawer's migration button and choices.

- Test and fixture maintainers use PascalCase for local constants.

### Upgrading

- Developers use Utils **4.2.0** or later under the new dependency; the Serializables API is unchanged and asset data needs no migration.

## [2.3.0] - 2026-12-05

### Added

- Developers use `SerNullable<T>` to serialize optional overrides for structs, reference types and collections supported by Unity; the API distinguishes absence from an explicit null override and supports fallback, equality and nullable-struct conversions through type-constrained helpers.

- Inspector users get a checkbox, inherited preview and source tooltip from `[InheritedValue]`; first enabling copies the source, and re-enabling preserves the old override. The drawer supports foldouts, lists, nesting, HideLabel, multi-edit, Undo and prefab revert. Play mode and read-only scopes also disable the checkbox; provider errors appear at the field.

### Fixed

- Odin reads and writes the semantic value of every `SerNullable<T>` through one accessor; string menus use Odin's standard Copy/Paste. Copying a null string is disabled, while the label menu can copy an explicit null override. Repaint preserves explicit null.

- Pasting into a null string override gives the correct runtime value, including empty strings after asset reload in single and multi-edit selections. One Undo/Redo keeps values and null states synchronized across the entire selection.

- Inspector users create classes/lists/arrays from a null override with `Create`, including multi-object selections containing both nulls and values; Undo restores the null state.

### Upgrading

- Developers upgrade to 2.3.0 for the additional API; existing field keys and GUIDs remain unchanged.

## [2.2.0] - 2026-12-04

### Added

- `SerType` and `SerType<T>` store exact type identities, cache missing results, preserve data through refactors and support generics, equality and conversion to SerType.

- The Inspector provides a compact value field, namespace picker, dedicated tooltip, ping/open-script actions, object or `.cs` drops, `[Required]`, multi-edit and Undo. Editor types show a warning when they cannot resolve in a build; type-filtering policy is shared with SerRef.

- `[SerTypeMigrateFrom]` provides explicit migration from old names, a target choice when several declarations match, and preservation of unmatched targets during multi-edit.

- The linker processor preserves types referenced only through SerType in YAML assets under Assets/Packages in IL2CPP builds. Developers must preserve binary assets and types assigned only by code themselves, following the SerType guide.

### Fixed

- Preserve SerType changes on prefab variants, nested prefabs and scene instances, including values inherited through multiple levels and list elements.

### Upgrading

- The additive changes use minor version **2.2.0** without changing existing field keys or GUIDs. Release Utils **4.1.0**, which contains the preceding line-tooltip work, first, then update the Serializables version and documentationUrl together at release. The minimum Utils dependency is 4.1.0; development uses both source packages locally.

## [2.1.0] - 2026-12-04

### Added

- Developers use `[AllowedReferenceTypes]` to restrict direct managed-reference pickers, `SerRef<T>` and individual `ListSerRef<T>` items by concrete type or marker/interface. Policy follows property ancestors and supports multiple levels and per-field policies.

- Package authors derive from `ReferenceTypePolicyAttribute` to declare the contract and type check; Editor integration connects to Odin's TypeFilter while preserving serialization constraints, the declared type and existing filters. The Editor implementation is internal.

- Inspector users see errors at the paths of old values that violate policy; the data is retained. Policy fields offer **Clear Reference** for explicit clearing and hide unfiltered type-changing routes; the generic builder does not run on policy fields.

### Fixed

- Developers can choose concrete types having only parameterized constructors through direct and wrapper policy pickers; the provider does not impose a parameterless constructor. Field `PolymorphicDrawerSettings` can retain instance-creation configuration.

- Users select types on policy fields through Utils' `ChoiceSearchWindow`; the bridge preserves the filtered type set, Undo/Redo and old data when the window is merely opened.

### Upgrading

- Project upgrades install Utils **4.0.2** or later under the new dependency. Preserve existing Serializables field keys, GUIDs, data and callers; attach policy only to fields needing restrictions and inspect old data reported invalid by the Inspector.

- Publishers use minor version **2.1.0** for the additive API; manifest version and documentationUrl stay at the released version until the release step.

## [2.0.2] - 2026-12-03

### Fixed

- Maintainers name the local `Styles` constant in `SerMoment.TryParse` using PascalCase; the API, serialized data and parsing behavior remain unchanged for users.

## [2.0.1] - 2026-12-03

### Fixed

- Ads maintainers use `nameof` for internal EnumMap fields from assembly `RiseOn.Ads.Editor`; friend access preserves the public API and serialized data.

## [2.0.0] - 2026-12-03

### Fixed

- Maintainers use the same tooling revision for launcher, lint and release; the validator checks metadata/GUIDs at `.androidlib` plugin roots.

### Shared synchronization

- Maintainers use the launcher, checklist and lint/release workflows at the same SHA/digest-verified UPM revision. Developers run `python tools/riseon.py check` according to CONTRIBUTING; tooling stays in the source repository and outside the package archive.

- Users find the source repository through package metadata and install the exact manifest version shown in the README example. Maintainers check C# bytes in the worktree, Git blobs and archive before release; the version stays unchanged until release.

### Fixed

- Users selecting multiple Unity objects can click **Update keys** while each EnumMap retains its own values; one Ctrl+Z undoes the entire operation. Null map fields let Odin provide its creation action without causing an error when the Inspector opens.

- `ContainsKey` returns `false` for undeclared numeric enum values, consistently with `TryGetValue`.

- EnumMap accepts enum aliases: one slot per number, with the ordinally smallest canonical name; Unity and JSON data accept every alias name. When several entries share a number, prefer the canonical name, then alias names in stored order, and finally numeric matching.

- `SerObject<T>.Value` returns `null` for destroyed Unity objects, consistently with `IsNull`. The drawer can edit plain Odin trees; trees with a Unity serialization root preserve Undo.

- `ListSerObject` callbacks use `nameof`, also checked when compiling the Player.

### Changed

- The Odin resolvers `ListSerObjectResolver<T>` and `ListSerRefResolver<T>` are internal implementations; Odin still registers them automatically using the pack's priority.

- The minimum `com.riseon.utils` dependency is **3.0.0**; development projects use local Utils sources until that dependency is released.

- Child READMEs focus on integration and stored data; users consult code declarations/XML documentation for member lists.

### Upgrading

- Editor tool authors remove direct references to `ListSerObjectResolver<T>` and `ListSerRefResolver<T>` and let Odin choose the resolver for `ListSerObject<T>` or `ListSerRef<T>` fields. Tools needing their own resolver derive from Odin's base resolver.

- The next Serializables release requires **major 2.0.0** to reflect the contract that removed `[FlattenSingleKey]` and the drop drawer for `SerObject<T>[]` or `List<SerObject<T>>` during 1.0.x. Remove `[FlattenSingleKey]` from fields; use `ListSerObject<T>` for the pack's picker/drop behavior. Do not change released tags.

- Project upgrades install Utils 3.0.0 with Serializables and update Utils callers according to its CHANGELOG. Manifest version and documentationUrl wait for the release step.

- Users with enum aliases inspect values and click **Update keys** to save one canonical entry per number. This changes neither field keys nor GUIDs and does not automatically modify project data.

## [1.0.6] - 2026-11-26

### Added

- `EnumMap` honors `[NoRowShade]` from `com.riseon.utils`: fields bearing it have no alternating row shading.

### Fixed

- The search field in the `EnumMap` bar is vertically centered; previously it touched the top edge because its search style was shorter than one line.

### Changed

- Update RiseOn dependencies to the versions released together: `com.riseon.utils` 2.0.0.

## [1.0.5] - 2026-11-20

### Changed

- Require Unity 6000.3, the development version: `package.json` declares `unity`, so Package Manager does not install the pack into older Unity projects.

- Update RiseOn dependencies to the versions released together: `com.riseon.utils` 1.0.18.

## [1.0.4] - 2026-11-20

### Added

- Drag objects from Project or Hierarchy into `ListSerObject`: dropping on a handle, the remove icon, a gap between rows or below the last row inserts at that position, shifting rows to open a slot; dropping on a row's object field assigns that field; dropping on the header appends and highlights the entire section.

- The `ListSerObject` + button opens the `SerObject` field's search window and appends the selected object; selecting None adds an empty row.

### Changed

- `EnumMap` is a collapsible section like those in RiseOn settings: its name is on the bar, search is on the bar while expanded, and keys use striped `SectionRows`. `HideLabel` draws only the rows, without the bar or frame, because the containing map already has a name and frame. The key-update button is named **Update keys** and sits in the warning box.

- `ListSerRef` and `ListSerObject` draw as `[SectionList]` sections: + on the bar, a remove icon on each row and draggable reorder handles. Require `com.riseon.utils` 1.0.15.

- Remove `EnumMap`'s special Alt+Shift+click: Alt+click on its foldout expands or collapses everything below through `RecursiveFoldoutDrawer` from `com.riseon.utils`, like every other foldout.

### Removed

- Remove `[FlattenSingleKey]`: single-member enum maps draw like other maps. Remove the attribute from fields using it.

- Remove the object-drop drawer for `SerObject<T>[]` arrays and `List<SerObject<T>>`: these are ordinary Odin lists. Change fields to `ListSerObject<T>` to accept object drops.

## [1.0.3] - 2026-09-28

### Changed

- Rename the JSON-converter symbol from `HAS_NEWTONSOFT` to `SERIALIZABLES_SUPPORT_NEWTONSOFT`, adding the package prefix to avoid collisions with project-defined symbols. Projects using the Newtonsoft package need no changes. Projects using a Newtonsoft DLL and a manually added `HAS_NEWTONSOFT` in *Scripting Define Symbols* must rename it or the JSON converters will not compile.

## [1.0.2] - 2026-09-25

### Fixed

- Because the pack uses Odin itself, it has its own `RiseOn.Serializables.Requirements` assembly: missing Odin Inspector or the `ODIN_INSPECTOR` define on the selected platform produces an error explicitly stating that this pack needs Odin.

## [1.0.1] - 2026-09-25

### Fixed

- Odin-dependent assemblies add `defineConstraints: ODIN_INSPECTOR`: they are skipped without Odin, and `RiseOn.Utils.Requirements` provides the explanatory error.

- The minimum `com.riseon.utils` dependency is 1.0.1.

## [1.0.0] - 2026-09-23

### Added

- `EnumMap<TKey, TValue>` is a serializable enum map with all keys always present. Each entry stores both the key's number and name so values survive inserted, deleted or renamed enum members. `[FlattenSingleKey]` draws a single-member enum map as one value field.

- `SerObject<T>` and `ListSerObject<T>` reference `UnityEngine.Object` through interfaces. The picker button opens the `com.riseon.utils` search window with the assigned value highlighted.

- `SerRef<T>` and `ListSerRef<T>` provide `[SerializeReference]` with a type picker for each item.

- `SerMoment` stores a time as Unix milliseconds and works like `DateTime` at UTC+0: arithmetic, comparison, formatting, parsing and conversion to and from `DateTime` and `DateTimeOffset`. Its collapsible drawer has a selectable, copyable UTC+0 header; expanded, it offers sliders for hours, minutes, seconds, milliseconds, day, month and year, and a context menu with Now and Reset. Network time is provided by `NetworkTime` in `com.riseon.utils.network`.

- `SerMoment`, `SerRef<T>` and `SerObject<T>` carry `[DataContract]`: Newtonsoft.Json can read and write them without the pack depending on Newtonsoft.

- JSON converters for `SerRef<T>` (without the `value` wrapper), `SerMoment` (a bare millisecond number) and `EnumMap<TKey, TValue>` (an entry array readable after enum changes) activate automatically when the project has `com.unity.nuget.newtonsoft-json`.

- Odin drawers for the types above.
