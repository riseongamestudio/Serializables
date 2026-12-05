using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RiseOn.Serializables.Editor;
using RiseOn.Serializables.PlayModeTests;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.Drawers;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Serializables.Tests {
    public class SerNullableEditTests {
        [Test] public void PastingStringIntoExplicitNullOverrideUpdatesSemanticValue() {
            var target = ScriptableObject.CreateInstance<NullableTarget>();
            target.text = new SerNullable<string>(null);
            try {
                using var tree = PropertyTree.Create(target);
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath("text");
                tree.RecordUndoForChanges = true;
                Undo.IncrementCurrentGroup();
                var property = wrapper.Children[nameof(SerNullable<int>.Value)];
                Clipboard.Copy("pasted", CopyModes.DeepCopy);
                Flush(property, () => {
                    wrapper.GetActiveDrawerChain();
                    Paste(property);
                });
                Assert.That(target.text.value, Is.EqualTo("pasted"), "paste updates serialized storage");
                Assert.That(target.text.Value, Is.EqualTo("pasted"), "runtime must read the value visible in Inspector");
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(target.text.HasValue, Is.True);
                Assert.That(target.text.Value, Is.Null);
                Undo.PerformRedo();
                Assert.That(target.text.Value, Is.EqualTo("pasted"));
                SaveReload(ref target);
                Assert.That(target.text.Value, Is.EqualTo("pasted"));
            } finally { Undo.ClearUndo(target); UnityEngine.Object.DestroyImmediate(target); }
        }
        [TestCase("", false)]
        [TestCase("", true)]
        [TestCase("replacement", false)]
        [TestCase("replacement", true)]
        public void PastingStringAfterAssetReloadUpdatesSemanticValue(string pasted, bool mixed) {
            var target = ScriptableObject.CreateInstance<NullableTarget>();
            target.text = new SerNullable<string>(null);
            SaveReload(ref target);
            Assert.That(target.text.value, Is.EqualTo(string.Empty));
            var second = ScriptableObject.CreateInstance<NullableTarget>();
            second.text = new SerNullable<string>("other target");
            try {
                using var tree = PropertyTree.Create(mixed ? new[] { target, second } : new[] { target });
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath("text");
                tree.RecordUndoForChanges = true;
                Undo.IncrementCurrentGroup();
                var property = wrapper.Children[nameof(SerNullable<int>.Value)];
                Clipboard.Copy(pasted, CopyModes.DeepCopy);
                Flush(property, () => {
                    wrapper.GetActiveDrawerChain();
                    Paste(property);
                });
                Assert.That(target.text.value, Is.EqualTo(pasted), "paste updates serialized storage");
                if (mixed) Assert.That(second.text.Value, Is.EqualTo(pasted), "second target accepts Paste");
                Assert.That(target.text.Value, Is.EqualTo(pasted), "runtime must read the value visible in Inspector");
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(target.text.HasValue, Is.True);
                Assert.That(target.text.Value, Is.Null);
                if (mixed) Assert.That(second.text.Value, Is.EqualTo("other target"), "one Undo restores every target");
                Undo.PerformRedo();
                Assert.That(target.text.Value, Is.EqualTo(pasted));
                if (mixed) Assert.That(second.text.Value, Is.EqualTo(pasted), "one Redo restores every target");
                SaveReload(ref target);
                Assert.That(target.text.Value, Is.EqualTo(pasted));
                Assert.That(target.text.isNull, Is.False);
                Assert.That(target.text.initialized, Is.True);
                if (mixed) {
                    SaveReload(ref second);
                    Assert.That(second.text.Value, Is.EqualTo(pasted));
                }
            } finally { Undo.ClearUndo(target); Undo.ClearUndo(second); UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(second); }
        }

        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("copied", false)]
        [TestCase(null, true)]
        [TestCase("", true)]
        [TestCase("copied", true)]
        public void StandardCopyUsesSemanticValueAndNeverCopiesStaleClipboard(string copied, bool reload) {
            var source = ScriptableObject.CreateInstance<NullableTarget>();
            var destination = ScriptableObject.CreateInstance<NullableTarget>();
            source.text = new SerNullable<string>(copied);
            destination.text = new SerNullable<string>("destination");
            if (reload) SaveReload(ref source);
            try {
                using var sourceTree = PropertyTree.Create(source);
                using var destinationTree = PropertyTree.Create(destination);
                sourceTree.UpdateTree();
                destinationTree.UpdateTree();
                var property = sourceTree.GetPropertyAtPath("text").Children[nameof(SerNullable<int>.Value)];
                Clipboard.Copy("unrelated old clipboard", CopyModes.DeepCopy);
                Flush(property, () => {
                    var copy = GetCommand(property, "Copy");
                    if (copied == null) {
                        Assert.That(copy, Is.Null, "Odin disables Copy when its clipboard cannot represent null");
                        Assert.That(Clipboard.Paste(), Is.EqualTo("unrelated old clipboard"));
                    } else {
                        Assert.That(copy, Is.Not.Null);
                        copy();
                    }
                });
                if (copied == null) return;
                var targetProperty = destinationTree.GetPropertyAtPath("text").Children[nameof(SerNullable<int>.Value)];
                Flush(targetProperty, () => GetCommand(targetProperty, "Paste")());
                Assert.That(destination.text.Value, Is.EqualTo(copied));
                SaveReload(ref destination);
                Assert.That(destination.text.Value, Is.EqualTo(copied));
            } finally {
                Undo.ClearUndo(source);
                Undo.ClearUndo(destination);
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(destination);
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("copied")]
        public void StandardWrapperMenuCopiesTheEntireNullableState(string copied) {
            var source = ScriptableObject.CreateInstance<NullableTarget>();
            var destination = ScriptableObject.CreateInstance<NullableTarget>();
            source.text = new SerNullable<string>(copied);
            destination.text = new SerNullable<string>("destination");
            SaveReload(ref source);
            try {
                using var sourceTree = PropertyTree.Create(source);
                using var destinationTree = PropertyTree.Create(destination);
                sourceTree.UpdateTree();
                destinationTree.UpdateTree();
                var original = sourceTree.GetPropertyAtPath("text");
                var target = destinationTree.GetPropertyAtPath("text");
                Flush(original, () => GetCommand(original, "Copy")());
                Flush(target, () => GetCommand(target, "Paste")());
                Assert.That(destination.text.HasValue, Is.True);
                Assert.That(destination.text.Value, Is.EqualTo(copied));
                SaveReload(ref destination);
                Assert.That(destination.text.Value, Is.EqualTo(copied));
            } finally {
                Undo.ClearUndo(source);
                Undo.ClearUndo(destination);
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(destination);
            }
        }

        private static IEnumerable StringTransitions() {
            foreach (var before in new string[] { null, "", "before" }) {
                foreach (var after in new string[] { null, "", "after" }) {
                    foreach (var multiple in new[] { false, true }) yield return new TestCaseData(before, after, multiple);
                }
            }
        }

        [TestCaseSource(nameof(StringTransitions))]
        public void EverySemanticStringWriteRoundTripsWithUndo(string before, string after, bool multiple) {
            var first = ScriptableObject.CreateInstance<NullableTarget>();
            var second = ScriptableObject.CreateInstance<NullableTarget>();
            first.text = new SerNullable<string>(before);
            second.text = new SerNullable<string>("second");
            SaveReload(ref first);
            try {
                using var tree = PropertyTree.Create(multiple ? new[] { first, second } : new[] { first });
                tree.RecordUndoForChanges = true;
                tree.UpdateTree();
                var property = tree.GetPropertyAtPath("text").Children[nameof(SerNullable<int>.value)];
                Assert.That(property.ValueEntry.WeakValues[0], Is.EqualTo(before), "Odin reads the runtime value, not reconstructed storage");
                Undo.IncrementCurrentGroup();
                Flush(property, () => tree.DelayActionUntilRepaint(() => {
                    for (var i = 0; i < property.ValueEntry.ValueCount; i++) property.ValueEntry.WeakValues[i] = after;
                }));
                Assert.That(first.text.Value, Is.EqualTo(after));
                if (multiple) Assert.That(second.text.Value, Is.EqualTo(after));
                Undo.FlushUndoRecordObjects();
                if (before != after || multiple) {
                    Undo.PerformUndo();
                    Assert.That(first.text.Value, Is.EqualTo(before));
                    if (multiple) Assert.That(second.text.Value, Is.EqualTo("second"));
                    Undo.PerformRedo();
                    Assert.That(first.text.Value, Is.EqualTo(after));
                    if (multiple) Assert.That(second.text.Value, Is.EqualTo(after));
                }
                SaveReload(ref first);
                Assert.That(first.text.Value, Is.EqualTo(after));
                Assert.That(first.text.isNull, Is.EqualTo(after == null));
                if (multiple) {
                    SaveReload(ref second);
                    Assert.That(second.text.Value, Is.EqualTo(after));
                }
            } finally {
                Undo.ClearUndo(first);
                Undo.ClearUndo(second);
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [TestCase("list")]
        [TestCase("array")]
        [TestCase("configuration")]
        public void SemanticReferenceWritesShareTheSameNullContract(string name) {
            var target = ScriptableObject.CreateInstance<NullableTarget>();
            target.list = new SerNullable<System.Collections.Generic.List<int>>(null);
            target.array = new SerNullable<int[]>(null);
            target.configuration = new SerNullable<NullableConfiguration>(null);
            SaveReload(ref target);
            try {
                using var tree = PropertyTree.Create(target);
                tree.RecordUndoForChanges = true;
                tree.UpdateTree();
                var property = tree.GetPropertyAtPath(name).Children[nameof(SerNullable<int>.value)];
                Assert.That(property.ValueEntry.WeakValues[0], Is.Null);
                object replacement = name is "list" ? new System.Collections.Generic.List<int> { 37 }
                    : name is "array" ? new[] { 37 } : new NullableConfiguration { count = 37 };
                Undo.IncrementCurrentGroup();
                Flush(property, () => property.ValueEntry.WeakValues[0] = replacement);
                using (var serialized = new SerializedObject(target)) Assert.That(serialized.FindProperty(name).FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue, Is.False);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                tree.UpdateTree();
                property.Parent.Update(forceUpdate: true);
                property.Update(forceUpdate: true);
                Assert.That(property.ValueEntry.WeakValues[0], Is.Null);
                Undo.PerformRedo();
                tree.UpdateTree();
                property.Parent.Update(forceUpdate: true);
                property.Update(forceUpdate: true);
                Assert.That(property.ValueEntry.WeakValues[0], Is.Not.Null);
                Flush(property, () => property.ValueEntry.WeakValues[0] = null);
                SaveReload(ref target);
                if (name is "list") Assert.That(target.list.Value, Is.Null);
                else if (name is "array") Assert.That(target.array.Value, Is.Null);
                else Assert.That(target.configuration.Value, Is.Null);
            } finally { Undo.ClearUndo(target); UnityEngine.Object.DestroyImmediate(target); }
        }

        [TestCase("list")]
        [TestCase("configuration")]
        [TestCase("array")]
        public void NullProviderCanCreateEditUndoRedoAndReload(string name) {
            var target = ScriptableObject.CreateInstance<NullableTarget>();
            try {
                using var serialized = new SerializedObject(target);
                var property = serialized.FindProperty(name);
                SerNullableEditor.SetOverride(property, true, new object[] { null });
                Assert.That(property.FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue, Is.True);
                Undo.FlushUndoRecordObjects();
                var type = name is "list" ? typeof(System.Collections.Generic.List<int>) : name is "array" ? typeof(int[]) : typeof(NullableConfiguration);
                SerNullableEditor.CreateValue(property, type);
                Assert.That(property.FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue, Is.False);
                Assert.That(property.FindPropertyRelative(nameof(SerNullable<int>.initialized)).boolValue, Is.True);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                serialized.Update();
                Assert.That(property.FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue, Is.True);
                Assert.That(property.FindPropertyRelative(nameof(SerNullable<int>.hasValue)).boolValue, Is.True);
                Undo.PerformRedo();
                serialized.Update();
                Assert.That(property.FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue, Is.False);
                var value = property.FindPropertyRelative(nameof(SerNullable<int>.value));
                if (value.isArray) {
                    value.arraySize = 1;
                    value.GetArrayElementAtIndex(0).intValue = 37;
                } else value.FindPropertyRelative("count").intValue = 37;
                serialized.ApplyModifiedProperties();
                SaveReload(ref target);
                if (name is "list") Assert.That(target.list.Value, Is.EqualTo(new[] { 37 }));
                else if (name is "array") Assert.That(target.array.Value, Is.EqualTo(new[] { 37 }));
                else Assert.That(target.configuration.Value.count, Is.EqualTo(37));
            } finally { Undo.ClearUndo(target); UnityEngine.Object.DestroyImmediate(target); }
        }

        [Test] public void CreateInMixedSelectionPreservesExistingValuesAndUndoRestoresNull() {
            var first = ScriptableObject.CreateInstance<NullableTarget>();
            var second = ScriptableObject.CreateInstance<NullableTarget>();
            first.list = new SerNullable<System.Collections.Generic.List<int>>(null);
            second.list = new SerNullable<System.Collections.Generic.List<int>>(new() { 42 });
            try {
                using var serialized = new SerializedObject(new UnityEngine.Object[] { first, second });
                SerNullableEditor.CreateValue(serialized.FindProperty("list"), typeof(System.Collections.Generic.List<int>));
                Assert.That(first.list.Value, Is.Empty);
                Assert.That(second.list.Value, Is.EqualTo(new[] { 42 }));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(first.list.Value, Is.Null);
                Assert.That(second.list.Value, Is.EqualTo(new[] { 42 }));
                Undo.PerformRedo();
                Assert.That(first.list.Value, Is.Empty);
                Assert.That(second.list.Value, Is.EqualTo(new[] { 42 }));
            } finally {
                Undo.ClearUndo(first);
                Undo.ClearUndo(second);
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [Test] public void EditingOneTargetRetainsOtherExplicitNullAfterSerialization() {
            var first = ScriptableObject.CreateInstance<NullableTarget>();
            var second = ScriptableObject.CreateInstance<NullableTarget>();
            first.text = new SerNullable<string>(null);
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(first), first);
            second.text = new SerNullable<string>("original");
            try {
                using var tree = PropertyTree.Create(first, second);
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath("text");
                var property = wrapper.Children[nameof(SerNullable<int>.value)];
                Flush(property, () => {
                    wrapper.GetActiveDrawerChain();
                    property.ValueEntry.WeakValues[1] = "changed";
                });
                Assert.That(first.text.Value, Is.Null);
                Assert.That(second.text.Value, Is.EqualTo("changed"));
            } finally {
                Undo.ClearUndo(first);
                Undo.ClearUndo(second);
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StringPasteCannotWriteDisabledOrInheritedOverride(bool inherited) {
            var target = ScriptableObject.CreateInstance<NullableTarget>();
            target.text = new SerNullable<string>(null);
            SaveReload(ref target);
            if (inherited) target.text.hasValue = false;
            try {
                using var tree = PropertyTree.Create(target);
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath("text");
                var property = wrapper.Children[nameof(SerNullable<int>.Value)];
                Clipboard.Copy(string.Empty, CopyModes.DeepCopy);
                Flush(property, () => {
                    wrapper.GetActiveDrawerChain();
                    if (!inherited) wrapper.State.Enabled = false;
                    var menu = new GenericMenu();
                    typeof(PropertyContextMenuDrawer).GetMethod("PopulateGenericMenu", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { property, menu });
                    property.PopulateGenericMenu(menu);
                    var entries = (IEnumerable)typeof(GenericMenu).GetProperty("menuItems", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(menu);
                    var paste = entries.Cast<object>().Single(item => ((GUIContent)item.GetType().GetField("content").GetValue(item)).text == "Paste");
                    var callback = (GenericMenu.MenuFunction)paste.GetType().GetField("func").GetValue(paste);
                    callback?.Invoke();
                });
                Assert.That(target.text.isNull, Is.True);
                Assert.That(target.text.HasValue, Is.EqualTo(!inherited));
            } finally { Undo.ClearUndo(target); UnityEngine.Object.DestroyImmediate(target); }
        }

        [TestCase("")]
        [TestCase("pasted")]
        public void SemanticPasteRecordsAndRevertsTheWholePrefabOverride(string pasted) {
            var path = "Assets/NullableEdit-" + Guid.NewGuid().ToString("N") + ".prefab";
            var source = new GameObject("Nullable text prefab");
            GameObject instance = null;
            try {
                source.AddComponent<SerNullablePrefabHost>().text = new SerNullable<string>(null);
                var prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var host = instance.GetComponent<SerNullablePrefabHost>();
                using var tree = PropertyTree.Create(host);
                tree.RecordUndoForChanges = true;
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath("text");
                var property = wrapper.Children[nameof(SerNullable<int>.Value)];
                Clipboard.Copy(pasted, CopyModes.DeepCopy);
                Undo.IncrementCurrentGroup();
                Flush(property, () => Paste(property));
                Flush(property, () => { });
                Flush(property, () => { });
                Assert.That(host.text.Value, Is.EqualTo(pasted));
                using var serialized = new SerializedObject(host);
                var stored = serialized.FindProperty("text");
                Assert.That(stored.FindPropertyRelative(nameof(SerNullable<int>.isNull)).prefabOverride, Is.True);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(host.text.Value, Is.Null);
                Undo.PerformRedo();
                Assert.That(host.text.Value, Is.EqualTo(pasted));
                serialized.Update();
                PrefabUtility.RevertPropertyOverride(stored, InteractionMode.AutomatedAction);
                Assert.That(host.text.Value, Is.Null);
                tree.UpdateTree();
                Clipboard.Copy("value only", CopyModes.DeepCopy);
                Flush(property, () => Paste(property));
                Flush(property, () => { });
                Flush(property, () => { });
                serialized.Update();
                PrefabUtility.ApplyPropertyOverride(stored, path, InteractionMode.AutomatedAction);
                tree.UpdateTree();
                Clipboard.Copy("changed value only", CopyModes.DeepCopy);
                Flush(property, () => Paste(property));
                Flush(property, () => { });
                Flush(property, () => { });
                var menu = new GenericMenu();
                Flush(property, () => typeof(PropertyContextMenuDrawer).GetMethod("PopulateGenericMenu", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { wrapper, menu }));
                var entries = (IEnumerable)typeof(GenericMenu).GetProperty("menuItems", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(menu);
                Assert.That(entries.Cast<object>().Any(item => ((GUIContent)item.GetType().GetField("content").GetValue(item)).text.StartsWith("Revert to prefab value")), Is.True, "wrapper menu sees value-only modifications");
            } finally {
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
                UnityEngine.Object.DestroyImmediate(source);
                AssetDatabase.DeleteAsset(path);
            }
        }

        private static void Paste(InspectorProperty property) {
            var callback = GetCommand(property, "Paste");
            Assert.That(callback, Is.Not.Null, "real enabled Odin Paste menu callback");
            callback();
        }

        private static GenericMenu.MenuFunction GetCommand(InspectorProperty property, string command) {
            var menu = new GenericMenu();
            // This is the builder called by Odin's AddRightClickArea, including its default commands.
            typeof(PropertyContextMenuDrawer).GetMethod("PopulateGenericMenu", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { property, menu });
            property.PopulateGenericMenu(menu);
            var entries = (IEnumerable)typeof(GenericMenu).GetProperty("menuItems", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(menu);
            var item = entries.Cast<object>().Single(entry => ((GUIContent)entry.GetType().GetField("content").GetValue(entry)).text == command);
            return (GenericMenu.MenuFunction)item.GetType().GetField("func").GetValue(item);
        }

        private static void SaveReload(ref NullableTarget target) {
            var path = "Assets/NullableEdit-" + Guid.NewGuid().ToString("N") + ".asset";
            try {
                Undo.ClearUndo(target);
                AssetDatabase.CreateAsset(target, path);
                AssetDatabase.SaveAssets();
                Resources.UnloadAsset(target);
                target = AssetDatabase.LoadAssetAtPath<NullableTarget>(path);
                var copy = UnityEngine.Object.Instantiate(target);
                AssetDatabase.DeleteAsset(path);
                target = copy;
            } finally { AssetDatabase.DeleteAsset(path); }
        }

        private static void Flush(InspectorProperty property, Action setup) {
            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            var stateType = typeof(GUIUtility).Assembly.GetType("UnityEngine.ObjectGUIState");
            using var state = (IDisposable)Activator.CreateInstance(stateType, true);
            var previous = Event.current;
            typeof(GUIUtility).GetMethod("BeginContainer", flags).Invoke(null, new object[] { state });
            Event.current = new Event { type = EventType.Repaint };
            typeof(GUIUtility).GetMethod("BeginGUI", flags).Invoke(null, new object[] { 1, 123456, 0 });
            try {
                setup();
                property.Tree.InvokeDelayedActions();
                property.Tree.ApplyChanges();
                property.Tree.UpdateTree();
            } finally {
                typeof(GUIUtility).GetMethod("EndGUI", flags).Invoke(null, new object[] { 0 });
                typeof(GUIUtility).GetMethod("EndContainer", flags).Invoke(null, null);
                Event.current = previous;
            }
        }
    }
}