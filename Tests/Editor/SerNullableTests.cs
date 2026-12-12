using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Serializables.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.ValueResolvers;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiseOn.Serializables.Tests {
    [EditorResources]
    public class SerNullableTests {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void CheckboxLaneClearsFoldoutAndElementPrefixAtEveryIndent(int indent) {
            foreach (var panel in new[] { 215f, 300f, 640f }) {
                foreach (var labelWidth in new[] { 70f, 90f, 110f, 160f }) {
                    var field = new Rect(15, 20, panel - 24, 18);
                    var checkbox = SerNullableEditor.GetCheckboxRect(field, indent);
                    var labelX = field.x + indent * 15;
                    Assert.That(checkbox.xMin, Is.GreaterThanOrEqualTo(0));
                    Assert.That(checkbox.xMax, Is.LessThanOrEqualTo(labelX - 6));
                    Assert.That(checkbox.xMax, Is.LessThan(field.xMax));
                    Assert.That(checkbox.y, Is.EqualTo(field.y + 1));
                    // The composite arrow occupies labelX - 6 through labelX - 2.
                    var paintedRight = checkbox.x + 11 * 0.8f;
                    Assert.That(paintedRight, Is.LessThan(labelX - 6));
                    var prefix = SerNullableEditor.GetElementLabelWidth(labelWidth, 61, indent);
                    Assert.That(prefix - indent * 15, Is.GreaterThanOrEqualTo(63));
                    Assert.That(prefix, Is.GreaterThanOrEqualTo(labelWidth));
                }
            }
        }

        [Test] public void EmptyThrowsAndUsesFallback() {
            var empty = default(SerNullable<int>);
            Assert.That(empty.HasValue, Is.False);
            Assert.Throws<InvalidOperationException>(() => _ = empty.Value);
            Assert.That(empty.GetValueOrDefault(42), Is.EqualTo(42));
        }

        [Test] public void PresentDefaultAndPresentNullAreOverrides() {
            Assert.That(new SerNullable<int>(0).HasValue, Is.True);
            var value = new SerNullable<string>(null);
            Assert.That(value.HasValue, Is.True);
            Assert.That(value.Value, Is.Null);
            Assert.That(value.GetValueOrDefault("inherited"), Is.Null);
            Assert.That(value, Is.Not.EqualTo(default(SerNullable<string>)));
        }

        [Test] public void ConversionsPreserveNullableSemantics() {
            int? absent = null;
            int? present = 42;
            Assert.That(SerNullable.FromNullable(absent).HasValue, Is.False);
            Assert.That(SerNullable.FromNullable(present).ToNullable(), Is.EqualTo(present));
            Assert.That(default(SerNullable<int>).ToNullable(), Is.Null);
            SerNullable<int> value = 8;
            Assert.That((int)value, Is.EqualTo(8));
        }

        [Test] public void ExplicitNullSurvivesUnityStringReconstruction() {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var copy = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            try {
                target.text = new SerNullable<string>(null);
                EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(target), copy);
                Assert.That(copy.text.HasValue, Is.True);
                Assert.That(copy.text.Value, Is.Null);
                Assert.That(copy.text.GetValueOrDefault("inherited"), Is.Null);
            } finally { Object.DestroyImmediate(target); Object.DestroyImmediate(copy); }
        }

        [Test] public void InheritedListIsCopiedIntoUnityStorage() {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var inherited = new List<int> { 2, 4, 8 };
            try {
                using var serialized = EditorResourcesAttribute.Serialized(target);
                SerNullableEditor.SetOverride(serialized.FindProperty(nameof(NullableTarget.list)), true, new object[] { inherited });
                Assert.That(target.list.Value, Is.EqualTo(inherited));
                target.list.Value[0] = 99;
                Assert.That(inherited[0], Is.EqualTo(2));
            } finally { Object.DestroyImmediate(target); }
        }

        [Test] public void InheritedClassIsCopiedAndNullOverrideSurvivesRoundTrip() {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var configuration = new NullableConfiguration { count = 5, limits = new List<int> { 7 } };
            try {
                using var serialized = EditorResourcesAttribute.Serialized(target);
                var property = serialized.FindProperty(nameof(NullableTarget.configuration));
                SerNullableEditor.SetOverride(property, true, new object[] { configuration });
                Assert.That(target.configuration.Value.count, Is.EqualTo(5));
                target.configuration.Value.limits[0] = 99;
                Assert.That(configuration.limits[0], Is.EqualTo(7));
                target.configuration = new SerNullable<NullableConfiguration>(null);
                EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(target), target);
                Assert.That(target.configuration.HasValue, Is.True);
                Assert.That(target.configuration.Value, Is.Null);
            } finally { Object.DestroyImmediate(target); }
        }

        [Test] public void EmptyEqualityIgnoresRetainedStorage() {
            var retained = new SerNullable<int>(5) { hasValue = false };
            Assert.That(retained, Is.EqualTo(default(SerNullable<int>)));
            Assert.That(retained.GetHashCode(), Is.EqualTo(default(SerNullable<int>).GetHashCode()));
            Assert.That(new SerNullable<int>(5), Is.EqualTo(new SerNullable<int>(5)));
        }

        [Test] public void UnityJsonRoundTripRetainsDisabledValueAndInitialization() {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var copy = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            try {
                target.gain = new SerNullable<float>(0.2f) { hasValue = false };
                target.vector = new SerNullable<Vector3>(new Vector3(1, 2, 3));
                target.list = new SerNullable<List<int>>(new List<int> { 2, 7 });
                EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(target), copy);
                Assert.That(copy.gain.HasValue, Is.False);
                Assert.That(copy.gain.value, Is.EqualTo(0.2f));
                Assert.That(copy.gain.initialized, Is.True);
                Assert.That(copy.vector.Value, Is.EqualTo(target.vector.Value));
                Assert.That(copy.list.Value, Is.EqualTo(new[] { 2, 7 }));
                Assert.That(copy.elements[0].HasValue, Is.False);
                Assert.That(copy.elements[1].Value, Is.EqualTo(4));
            } finally {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(copy);
            }
        }

        [Test] public void FirstEnableInheritsAndReenableRetainsEditedZeroAcrossReload() {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            try {
                using var serialized = EditorResourcesAttribute.Serialized(target);
                var property = serialized.FindProperty(nameof(NullableTarget.gain));
                SerNullableEditor.SetOverride(property, true, new object[] { 0.75f });
                Assert.That(target.gain.Value, Is.EqualTo(0.75f));
                property.FindPropertyRelative(nameof(SerNullable<int>.value)).floatValue = 0;
                serialized.ApplyModifiedProperties();
                SerNullableEditor.SetOverride(property, false, null);
                var json = EditorJsonUtility.ToJson(target);
                EditorJsonUtility.FromJsonOverwrite(json, target);
                serialized.Update();
                SerNullableEditor.SetOverride(property, true, new object[] { 0.9f });
                Assert.That(target.gain.Value, Is.Zero);
            } finally { Object.DestroyImmediate(target); }
        }

        [Test] public void EachToggleIsOneUndoAndRedoRestoresBothStateAndSeed() {
            var target = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            try {
                using var serialized = EditorResourcesAttribute.Serialized(target);
                var property = serialized.FindProperty(nameof(NullableTarget.gain));
                SerNullableEditor.SetOverride(property, true, new object[] { 0.75f });
                Undo.FlushUndoRecordObjects();
                SerNullableEditor.SetOverride(property, false, null);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(target.gain.Value, Is.EqualTo(0.75f));
                Undo.PerformUndo();
                Assert.That(target.gain.HasValue, Is.False);
                Assert.That(target.gain.initialized, Is.False);
                Undo.PerformRedo();
                Assert.That(target.gain.Value, Is.EqualTo(0.75f));
            } finally { Undo.ClearUndo(target); Object.DestroyImmediate(target); }
        }

        [Test] public void MultiObjectEnableUsesEachInheritedValueAndRetainsExistingOverride() {
            var first = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var second = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            try {
                using var serialized = EditorResourcesAttribute.Serialized(new Object[] { first, second });
                var property = serialized.FindProperty(nameof(NullableTarget.gain));
                SerNullableEditor.SetOverride(property, true, new object[] { 0.1f, 0.9f });
                Assert.That(first.gain.Value, Is.EqualTo(0.1f));
                Assert.That(second.gain.Value, Is.EqualTo(0.9f));
                SerNullableEditor.SetOverride(property, false, null);
                SerNullableEditor.SetOverride(property, true, new object[] { 4f, 5f });
                Assert.That(first.gain.Value, Is.EqualTo(0.1f));
                Assert.That(second.gain.Value, Is.EqualTo(0.9f));
            } finally { Object.DestroyImmediate(first); Object.DestroyImmediate(second); }
        }

        [Test] public void ProviderResolvesEachSelectedOwner() {
            var first = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            var second = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<NullableTarget>());
            try {
                first.inherited = 0.2f;
                second.inherited = 0.8f;
                using var tree = EditorResourcesAttribute.Tree(first, second);
                var property = tree.GetPropertyAtPath(nameof(NullableTarget.gain));
                var attribute = property.GetAttribute<InheritedValueAttribute>();
                var resolver = ValueResolver.Get<float>(property, attribute.Value);
                Assert.That(resolver.HasError, Is.False);
                Assert.That(resolver.GetValue(0), Is.EqualTo(0.2f));
                Assert.That(resolver.GetValue(1), Is.EqualTo(0.8f));
                Assert.That(ValueResolver.Get<string>(property, attribute.Source).GetValue(), Is.EqualTo("Audio defaults"));
            } finally { Object.DestroyImmediate(first); Object.DestroyImmediate(second); }
        }
    }
}