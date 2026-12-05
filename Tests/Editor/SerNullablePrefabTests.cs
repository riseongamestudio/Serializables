using System;
using NUnit.Framework;
using RiseOn.Serializables.Editor;
using RiseOn.Serializables.PlayModeTests;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiseOn.Serializables.Tests {
    public class SerNullablePrefabTests {
        [Test] public void PrefabOverrideRevertsStateSeedAndStoredValue() {
            var folder = "Assets/NullableTest-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring(7));
            var source = new GameObject("Nullable prefab");
            GameObject instance = null;
            try {
                source.AddComponent<SerNullablePrefabHost>();
                var prefab = PrefabUtility.SaveAsPrefabAsset(source, folder + "/Base.prefab");
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var host = instance.GetComponent<SerNullablePrefabHost>();
                using var serialized = new SerializedObject(host);
                var property = serialized.FindProperty("gain");
                SerNullableEditor.SetOverride(property, true, new object[] { 0.65f });
                Assert.That(property.FindPropertyRelative(nameof(SerNullable<int>.hasValue)).prefabOverride, Is.True);
                Assert.That(property.FindPropertyRelative(nameof(SerNullable<int>.value)).prefabOverride, Is.True);
                PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction);
                Assert.That(host.gain.HasValue, Is.False);
                Assert.That(host.gain.initialized, Is.False);
                SerNullableEditor.SetOverride(property, true, new object[] { 0.85f });
                Assert.That(host.gain.Value, Is.EqualTo(0.85f));
            } finally {
                if (instance != null) Object.DestroyImmediate(instance);
                Object.DestroyImmediate(source);
                AssetDatabase.DeleteAsset(folder);
            }
        }

        [Test] public void SerializedCopyPasteCopiesStateAndRetainedValue() {
            var first = ScriptableObject.CreateInstance<NullableTarget>();
            var second = ScriptableObject.CreateInstance<NullableTarget>();
            try {
                first.gain = new SerNullable<float>(0.4f) { hasValue = false };
                using var original = new SerializedObject(first);
                using var copy = new SerializedObject(second);
                copy.CopyFromSerializedProperty(original.FindProperty("gain"));
                copy.ApplyModifiedProperties();
                SerNullableEditor.SetOverride(copy.FindProperty("gain"), true, new object[] { 0.9f });
                Assert.That(second.gain.Value, Is.EqualTo(0.4f));
            } finally { Object.DestroyImmediate(first); Object.DestroyImmediate(second); }
        }
    }
}