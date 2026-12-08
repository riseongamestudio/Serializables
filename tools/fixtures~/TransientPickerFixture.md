The acceptance tool copies `TransientPickerFixture.cs` into a disposable project's
`Assets/Editor`. In batchmode, it observes Unity's internal HostView event and marks
only the new ChoiceSearchWindow/SearchListWindow containers with Unity's transient
context-menu identity before native Show. This prevents native geometry persistence
without changing EditorPrefs, engine binaries, static engine fields, or the guard.

Unity 6000.3 can create the list window recursively during the owner's CreateGUI.
Both unparented containers are validated against their picker hosts and armed before
the inner Show. Unsupported bindings or unrelated orphan windows fail acceptance.
Policy, callback and Undo assertions remain unchanged.

The relevant engine ordering and geometry behavior are documented in Unity's
6000.3 EditorWindow.cs, HostView.cs and ContainerWindow.cs reference sources:
https://github.com/Unity-Technologies/UnityCsReference/tree/6000.3/Editor/Mono
