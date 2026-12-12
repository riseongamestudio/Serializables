using System;
using System.Collections;
using Sirenix.OdinInspector.Editor;
using Sirenix.Serialization;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Serializables.Editor {
    internal static class SerNullableEditor {
        internal static Rect GetCheckboxRect(Rect field, int indent) {
            return InspectorRects.Whole(new Rect(field.x + indent * 15 - 15, field.y + 1, 9, EditorGUIUtility.singleLineHeight));
        }

        internal static float GetElementLabelWidth(float configuredWidth, float textWidth, int indent) {
            return Mathf.Max(configuredWidth, textWidth + indent * 15 + 2);
        }

        internal static bool CanEdit(InspectorProperty property) {
            if (Application.isPlaying || !property.ValueEntry.IsEditable || property.Tree.UnitySerializedObject == null) return false;
            for (var current = property; current != null; current = current.Parent) if (!current.State.Enabled) return false;
            return true;
        }

        internal static void CreateValue(SerializedProperty property, Type type) {
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create nullable value");
            foreach (var target in property.serializedObject.targetObjects) {
                using var serialized = new SerializedObject(target);
                var current = serialized.FindProperty(property.propertyPath);
                if (!current.FindPropertyRelative(nameof(SerNullable<int>.hasValue)).boolValue || !current.FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue) continue;
                var value = current.FindPropertyRelative(nameof(SerNullable<int>.value));
                if (value.isArray) value.arraySize = 0;
                else value.boxedValue = UnitySerializationUtility.CreateDefaultUnityInitializedObject(type);
                current.FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue = false;
                current.FindPropertyRelative(nameof(SerNullable<int>.initialized)).boolValue = true;
                serialized.ApplyModifiedProperties();
            }
            Undo.CollapseUndoOperations(group);
            property.serializedObject.Update();
        }

        internal static void SetOverride(SerializedProperty property, bool enabled, object[] inherited) {
            var targets = property.serializedObject.targetObjects;
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set nullable override");
            for (var i = 0; i < targets.Length; i++) {
                using var serialized = new SerializedObject(targets[i]);
                var current = serialized.FindProperty(property.propertyPath);
                var hasValue = current.FindPropertyRelative(nameof(SerNullable<int>.hasValue));
                var initialized = current.FindPropertyRelative(nameof(SerNullable<int>.initialized));
                if (enabled && !hasValue.boolValue && !initialized.boolValue) {
                    if (inherited != null) {
                        Assign(current.FindPropertyRelative(nameof(SerNullable<int>.value)), inherited[i]);
                        current.FindPropertyRelative(nameof(SerNullable<int>.isNull)).boolValue = inherited[i] == null;
                    }
                    initialized.boolValue = true;
                }
                hasValue.boolValue = enabled;
                serialized.ApplyModifiedProperties();
            }
            Undo.CollapseUndoOperations(group);
            property.serializedObject.Update();

            static void Assign(SerializedProperty destination, object value) {
                if (destination.isArray && destination.propertyType is not SerializedPropertyType.String) {
                    var list = (IList)value;
                    destination.arraySize = list?.Count ?? 0;
                    if (list != null) for (var i = 0; i < list.Count; i++) Assign(destination.GetArrayElementAtIndex(i), list[i]);
                } else if (value != null || destination.propertyType is not SerializedPropertyType.Generic) {
                    destination.boxedValue = value;
                }
            }
        }
    }
}