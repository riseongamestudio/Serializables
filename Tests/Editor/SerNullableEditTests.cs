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
    [EditorResources]
    public class SerNullableEditTests {
        [Test] public void PastingStringIntoExplicitNullOverrideUpdatesSemanticValue() {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            target.text = new SerNullable<string>(null);
            try {
                using var tree = EditorResourcesAttribute.Tree(target);
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath(nameof(NullableTarget.text));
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
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            target.text = new SerNullable<string>(null);
            SaveReload(ref target);
            Assert.That(target.text.value, Is.EqualTo(string.Empty));
            var second = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            second.text = new SerNullable<string>("other target");
            try {
                using var tree = EditorResourcesAttribute.Tree(mixed ? new[] { target, second } : new[] { target });
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath(nameof(NullableTarget.text));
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
            var source = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var destination = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            source.text = new SerNullable<string>(copied);
            destination.text = new SerNullable<string>("destination");
            if (reload) SaveReload(ref source);
            try {
                using var sourceTree = EditorResourcesAttribute.Tree(source);
                using var destinationTree = EditorResourcesAttribute.Tree(destination);
                sourceTree.UpdateTree();
                destinationTree.UpdateTree();
                var property = sourceTree.GetPropertyAtPath(nameof(NullableTarget.text)).Children[nameof(SerNullable<int>.Value)];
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
                var targetProperty = destinationTree.GetPropertyAtPath(nameof(NullableTarget.text)).Children[nameof(SerNullable<int>.Value)];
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
            var source = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var destination = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            source.text = new SerNullable<string>(copied);
            destination.text = new SerNullable<string>("destination");
            SaveReload(ref source);
            try {
                using var sourceTree = EditorResourcesAttribute.Tree(source);
                using var destinationTree = EditorResourcesAttribute.Tree(destination);
                sourceTree.UpdateTree();
                destinationTree.UpdateTree();
                var original = sourceTree.GetPropertyAtPath(nameof(NullableTarget.text));
                var target = destinationTree.GetPropertyAtPath(nameof(NullableTarget.text));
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
            var first = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var second = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            first.text = new SerNullable<string>(before);
            second.text = new SerNullable<string>("second");
            SaveReload(ref first);
            try {
                using var tree = EditorResourcesAttribute.Tree(multiple ? new[] { first, second } : new[] { first });
                tree.RecordUndoForChanges = true;
                tree.UpdateTree();
                var property = tree.GetPropertyAtPath(nameof(NullableTarget.text)).Children[nameof(SerNullable<int>.value)];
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

        [TestCase(nameof(NullableTarget.list))]
        [TestCase(nameof(NullableTarget.array))]
        [TestCase(nameof(NullableTarget.configuration))]
        public void SemanticReferenceWritesShareTheSameNullContract(string name) {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            target.list = new SerNullable<System.Collections.Generic.List<int>>(null);
            target.array = new SerNullable<int[]>(null);
            target.configuration = new SerNullable<NullableConfiguration>(null);
            SaveReload(ref target);
            try {
                using var tree = EditorResourcesAttribute.Tree(target);
                tree.RecordUndoForChanges = true;
                tree.UpdateTree();
                var property = tree.GetPropertyAtPath(name).Children[nameof(SerNullable<int>.value)];
                Assert.That(property.ValueEntry.WeakValues[0], Is.Null);
                object replacement = name is "list" ? new System.Collections.Generic.List<int> { 37 }
                    : name is "array" ? new[] { 37 } : new NullableConfiguration { count = 37 };
                Undo.IncrementCurrentGroup();
                Flush(property, () => property.ValueEntry.WeakValues[0] = replacement);
                using (var serialized = EditorResourcesAttribute.Serialized(target)) Assert.That(serialized.FindProperty(name).FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue, Is.False);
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

        [TestCase(nameof(NullableTarget.list))]
        [TestCase(nameof(NullableTarget.configuration))]
        [TestCase(nameof(NullableTarget.array))]
        public void NullProviderCanCreateEditUndoRedoAndReload(string name) {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            try {
                using var serialized = EditorResourcesAttribute.Serialized(target);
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
                } else value.FindPropertyRelative(nameof(NullableConfiguration.count)).intValue = 37;
                serialized.ApplyModifiedProperties();
                SaveReload(ref target);
                if (name is "list") Assert.That(target.list.Value, Is.EqualTo(new[] { 37 }));
                else if (name is "array") Assert.That(target.array.Value, Is.EqualTo(new[] { 37 }));
                else Assert.That(target.configuration.Value.count, Is.EqualTo(37));
            } finally { Undo.ClearUndo(target); UnityEngine.Object.DestroyImmediate(target); }
        }

        [Test] public void CreateInMixedSelectionPreservesExistingValuesAndUndoRestoresNull() {
            var first = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var second = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            first.list = new SerNullable<System.Collections.Generic.List<int>>(null);
            second.list = new SerNullable<System.Collections.Generic.List<int>>(new() { 42 });
            try {
                using var serialized = EditorResourcesAttribute.Serialized(new UnityEngine.Object[] { first, second });
                SerNullableEditor.CreateValue(serialized.FindProperty(nameof(NullableTarget.list)), typeof(System.Collections.Generic.List<int>));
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
            var first = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var second = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            first.text = new SerNullable<string>(null);
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(first), first);
            second.text = new SerNullable<string>("original");
            try {
                using var tree = EditorResourcesAttribute.Tree(first, second);
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath(nameof(NullableTarget.text));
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
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            target.text = new SerNullable<string>(null);
            SaveReload(ref target);
            if (inherited) target.text.hasValue = false;
            try {
                using var tree = EditorResourcesAttribute.Tree(target);
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath(nameof(NullableTarget.text));
                var property = wrapper.Children[nameof(SerNullable<int>.Value)];
                Clipboard.Copy(string.Empty, CopyModes.DeepCopy);
                Flush(property, () => {
                    wrapper.GetActiveDrawerChain();
                    if (!inherited) wrapper.State.Enabled = false;
                    if (property.ValueEntry.IsEditable && RiseOn.Serializables.Editor.SerNullableEditor.CanEdit(wrapper)) property.ValueEntry.WeakSmartValue = Clipboard.Paste<string>();
                });
                Assert.That(target.text.isNull, Is.True);
                Assert.That(target.text.HasValue, Is.EqualTo(!inherited));
            } finally { Undo.ClearUndo(target); UnityEngine.Object.DestroyImmediate(target); }
        }

        [TestCase("")]
        [TestCase("pasted")]
        public void SemanticPasteRecordsAndRevertsTheWholePrefabOverride(string pasted) {
            var path = "Assets/NullableEdit-" + Guid.NewGuid().ToString("N") + ".prefab";
            var source = EditorResourcesAttribute.Keep(new GameObject("Nullable text prefab"));
            GameObject instance = null;
            try {
                source.AddComponent<SerNullablePrefabHost>().text = new SerNullable<string>(null);
                var prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var host = instance.GetComponent<SerNullablePrefabHost>();
                using var tree = EditorResourcesAttribute.Tree(host);
                tree.RecordUndoForChanges = true;
                tree.UpdateTree();
                var wrapper = tree.GetPropertyAtPath(nameof(NullableTarget.text));
                var property = wrapper.Children[nameof(SerNullable<int>.Value)];
                Clipboard.Copy(pasted, CopyModes.DeepCopy);
                Undo.IncrementCurrentGroup();
                Flush(property, () => Paste(property));
                Flush(property, () => { });
                Flush(property, () => { });
                Assert.That(host.text.Value, Is.EqualTo(pasted));
                using var serialized = EditorResourcesAttribute.Serialized(host);
                var stored = serialized.FindProperty(nameof(NullableTarget.text));
                Assert.That(stored.FindPropertyRelative(nameof(SerNullable<int>.isNull)).prefabOverride, Is.True);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(host.text.Value, Is.Null);
                Undo.PerformRedo();
                Assert.That(host.text.Value, Is.EqualTo(pasted));
                // Prefab Apply/Revert replaces backing state; reacquire its serialized view.
                using (var live = new SerializedObject(host)) PrefabUtility.RevertPropertyOverride(live.FindProperty(nameof(NullableTarget.text)), InteractionMode.AutomatedAction);
                Assert.That(host.text.Value, Is.Null);
                tree.UpdateTree();
                Clipboard.Copy("value only", CopyModes.DeepCopy);
                Flush(property, () => Paste(property));
                Flush(property, () => { });
                Flush(property, () => { });
                using (var live = new SerializedObject(host)) PrefabUtility.ApplyPropertyOverride(live.FindProperty(nameof(NullableTarget.text)), path, InteractionMode.AutomatedAction);
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<SerNullablePrefabHost>().text.Value, Is.EqualTo("value only"), "Apply commits the whole semantic wrapper.");
                tree.UpdateTree();
                Clipboard.Copy("changed value only", CopyModes.DeepCopy);
                Flush(property, () => Paste(property));
                Flush(property, () => { });
                Flush(property, () => { });
                using var finalSerialized = new SerializedObject(host);
                using var finalStored = finalSerialized.FindProperty(nameof(NullableTarget.text));
                Assert.That(host.text.Value, Is.EqualTo("changed value only"), "The public Paste callback changes the semantic value first.");
                Assert.That(finalStored.prefabOverride, Is.True, "value-only changes remain a real prefab override");
                PrefabUtility.RevertPropertyOverride(finalStored, InteractionMode.AutomatedAction);
                Assert.That(host.text.Value, Is.EqualTo("value only"), "Revert restores the applied semantic wrapper.");

            } finally {
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
                UnityEngine.Object.DestroyImmediate(source);
                AssetDatabase.DeleteAsset(path);
            }
        }

        private static void Paste(InspectorProperty property) {
            Assert.That(property.ValueEntry.IsEditable, Is.True);
            property.Tree.DelayActionUntilRepaint(() => {
                for (var index = 0; index < property.ValueEntry.ValueCount; index++) property.ValueEntry.WeakValues[index] = Clipboard.Paste();
                GUIHelper.RequestRepaint();
            });
        }

        private static Action GetCommand(InspectorProperty property, string command) {
            if (!property.ValueEntry.IsEditable) return null;
            if (command is "Copy") {
                var value = property.ValueEntry.WeakSmartValue;
                return value is null ? null : () => Clipboard.Copy(value, CopyModes.DeepCopy);
            }
            return () => {
                property.Tree.DelayActionUntilRepaint(() => {
                    for (var index = 0; index < property.ValueEntry.ValueCount; index++) property.ValueEntry.WeakValues[index] = Clipboard.Paste();
                    GUIHelper.RequestRepaint();
                });
            };
        }

        private static void SaveReload(ref NullableTarget target) {
            var path = "Assets/NullableEdit-" + Guid.NewGuid().ToString("N") + ".asset";
            try {
                Undo.ClearUndo(target);
                EditorResourcesAttribute.CreateAsset(target, path);
                AssetDatabase.SaveAssets();
                Resources.UnloadAsset(target);
                target = AssetDatabase.LoadAssetAtPath<NullableTarget>(path);
                var copy = UnityEngine.Object.Instantiate(target);
                AssetDatabase.DeleteAsset(path);
                target = copy;
            } finally { AssetDatabase.DeleteAsset(path); }
        }

        private static void Flush(InspectorProperty property, Action setup) {
            var window = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<PublicGuiWindow>());
            Exception failure = null;
            var invoked = false;
            window.Draw = () => {
                if (invoked || Event.current.type is not EventType.Repaint) return;
                invoked = true;
                try { setup(); property.Tree.InvokeDelayedActions(); property.Tree.ApplyChanges(); property.Tree.UpdateTree(); }
                catch (Exception error) { failure = error; }
            };
            try {
                window.ShowUtility();
                window.SendEvent(new Event { type = EventType.Layout });
                window.SendEvent(new Event { type = EventType.Repaint });
                Assert.That(invoked, Is.True, "Unity must dispatch the public window repaint.");
                if (failure is not null) throw failure;
            } finally { window.Draw = null; window.Close(); }
        }
    }
    internal sealed class PublicGuiWindow : EditorWindow {
        internal Action Draw { get; set; }
        private void OnGUI() => Draw?.Invoke();
    }
}