using System;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.ValueResolvers;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Serializables.Editor {
    internal interface ISerNullablePreview { PropertyTree PreviewTree { get; } }
    internal sealed class SerNullableDrawer<T> : OdinValueDrawer<SerNullable<T>>, IDisposable, ISerNullablePreview {
        private sealed class Preview {
            public T value;
        }

        private ValueResolver<T> inherited;
        private ValueResolver<string> source;
        private PropertyTree previewTree;
        PropertyTree ISerNullablePreview.PreviewTree => previewTree;
        private Preview[] previews;
        private InspectorProperty valueProperty;
        private static GUIStyle checkboxStyle;

        protected override void Initialize() {
            checkboxStyle ??= new GUIStyle(EditorStyles.toggle) { overflow = new RectOffset(), fixedWidth = 0, fixedHeight = 0 };
            var attribute = Property.GetAttribute<InheritedValueAttribute>();
            if (attribute != null) {
                inherited = ValueResolver.Get<T>(Property, attribute.Value);
                source = ValueResolver.Get<string>(Property, attribute.Source);
            }
            previews = new Preview[ValueEntry.ValueCount];
            for (var i = 0; i < previews.Length; i++) previews[i] = new Preview();
            previewTree = PropertyTree.Create(previews);
            valueProperty = Property.Children[nameof(SerNullable<T>.value)];
            previewTree.GetRootProperty(0).Info.GetEditableAttributesList().AddRange(valueProperty.Attributes);
            previewTree.GetRootProperty(0).RefreshSetup();
        }

        protected override void DrawPropertyLayout(GUIContent label) {
            if (inherited?.HasError is true || source?.HasError is true) {
                ValueResolver.DrawErrors(inherited, source);
                return;
            }
            var serialized = Property.Tree.UnitySerializedObject;
            var property = serialized?.FindProperty(Property.UnityPropertyPath);
            var state = property?.FindPropertyRelative(nameof(SerNullable<T>.hasValue));
            var active = state?.boolValue ?? ValueEntry.SmartValue.HasValue;
            var mixed = state?.hasMultipleDifferentValues ?? false;
            var canEdit = property != null && GUI.enabled && ValueEntry.IsEditable && Property.State.Enabled && !Application.isPlaying;
            var content = label == null ? null : new GUIContent(label);
            var elementLabel = content == null && Property.Parent?.ChildResolver is ICollectionResolver;
            if (elementLabel) content = new GUIContent("Element " + Property.Index);
            var tooltip = inherited == null ? label?.tooltip : source.GetValue();
            if (content != null) content.tooltip = tooltip;
            var unknownList = inherited == null && valueProperty.ChildResolver is ICollectionResolver;
            var unknownComposite = inherited == null && valueProperty.Children.Count > 0
                && typeof(T).Namespace != "UnityEngine" && typeof(T) != typeof(string) && !typeof(T).IsPrimitive && !typeof(T).IsEnum;
            var unknownContainer = unknownList || unknownComposite;
            if (unknownContainer && !active && content != null) {
                content.tooltip = "The inherited value is not provided. Showing the retained override.";
            }

            GUILayout.BeginVertical();
            var start = GUILayoutUtility.GetRect(0, 0);
            var checkbox = InspectorRects.Draw(SerNullableEditor.GetCheckboxRect(start, EditorGUI.indentLevel));
            var wasMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = mixed;
            using (new EditorGUI.DisabledScope(!canEdit)) {
                EditorGUI.BeginChangeCheck();
                var indent = EditorGUI.indentLevel;
                EditorGUI.indentLevel = 0;
                var next = GUI.Toggle(checkbox, active, new GUIContent(string.Empty, tooltip), GUIStyle.none);
                if (Event.current.type is EventType.Repaint) {
                    var glyph = InspectorRects.Draw(new Rect(checkbox.x, checkbox.y + 3, 11, 12));
                    // Unity's toggle glyph exceeds its rect; shrink only its paint to clear the foldout lane.
                    var matrix = GUI.matrix;
                    GUIUtility.ScaleAroundPivot(new Vector2(0.8f, 0.8f), new Vector2(glyph.x, glyph.center.y));
                    checkboxStyle.Draw(glyph, GUIContent.none, false, false, active && !mixed, false);
                    if (mixed) EditorGUI.DrawRect(InspectorRects.Draw(new Rect(glyph.x + 3, glyph.y + 5, 6, 2)), GUI.enabled ? new Color(0.8f, 0.8f, 0.8f) : new Color(0.4f, 0.4f, 0.4f));
                    GUI.matrix = matrix;
                }
                EditorGUI.indentLevel = indent;
                if (EditorGUI.EndChangeCheck()) {
                    if (mixed) next = true;
                    var values = inherited == null ? null : new object[previews.Length];
                    if (values != null) for (var i = 0; i < values.Length; i++) values[i] = inherited.GetValue(i);
                    if (inherited?.HasError is not true && source?.HasError is not true) {
                        SerNullableEditor.SetOverride(property, next, values);
                        Property.Tree.UpdateTree();
                    }
                }
            }
            EditorGUI.showMixedValue = wasMixed;

            if (elementLabel) GUIHelper.PushLabelWidth(SerNullableEditor.GetElementLabelWidth(EditorGUIUtility.labelWidth, EditorStyles.label.CalcSize(content).x, EditorGUI.indentLevel));
            using (new EditorGUI.DisabledScope(!canEdit)) {
                if (active && !mixed) {
                    var nullCount = 0;
                    if (!typeof(T).IsValueType && typeof(T) != typeof(string) && !typeof(UnityEngine.Object).IsAssignableFrom(typeof(T))) {
                        for (var i = 0; i < ValueEntry.ValueCount; i++) if (ValueEntry.Values[i].isNull) nullCount++;
                    }
                    if (nullCount > 0) {
                        var row = EditorGUILayout.GetControlRect();
                        var field = EditorGUI.PrefixLabel(row, content ?? GUIContent.none);
                        var button = new Rect(Mathf.Max(field.x, field.xMax - 45), field.y, Mathf.Min(45, field.width), field.height);
                        GUI.Label(InspectorRects.Draw(new Rect(field.x, field.y, Mathf.Max(0, button.x - field.x - 4), field.height)), nullCount == ValueEntry.ValueCount ? "Null" : "—");
                        if (GUI.Button(InspectorRects.Draw(button), new GUIContent("Create", "Create values for null overrides in the selection."))) {
                            SerNullableEditor.CreateValue(property, typeof(T));
                            Property.Tree.UpdateTree();
                        }
                    } else valueProperty.Draw(content);
                    EditorGUI.showMixedValue = wasMixed;
                } else if (inherited != null || mixed || unknownContainer) {
                    for (var i = 0; i < previews.Length; i++) {
                        var value = ValueEntry.Values[i];
                        previews[i].value = value.HasValue ? value.Value : inherited != null ? inherited.GetValue(i)
                            : unknownContainer && value.value is not null ? value.value
                            : unknownList ? (T)(typeof(T).IsArray ? Array.CreateInstance(typeof(T).GetElementType(), 0) : Activator.CreateInstance(typeof(T))) : default;
                    }
                    previewTree.BeginDraw(false);
                    var preview = previewTree.GetRootProperty(0);
                    preview.State.Expanded = valueProperty.State.Expanded;
                    using (new EditorGUI.DisabledScope(true)) preview.Draw(content);
                    valueProperty.State.Expanded = preview.State.Expanded;
                    previewTree.EndDraw();
                    if (unknownContainer && !mixed) {
                        using (new EditorGUI.DisabledScope(true)) EditorGUILayout.TextField(GUIContent.none, "Default");
                    }
                } else {
                    using (new EditorGUI.DisabledScope(true)) EditorGUILayout.TextField(content ?? GUIContent.none, "Default");
                }
            }
            if (elementLabel) GUIHelper.PopLabelWidth();
            GUILayout.EndVertical();
        }

        public void Dispose() {
            previewTree?.Dispose();
        }
    }
}