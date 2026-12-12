using System;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Serializables.Editor {
    internal sealed class NullableFoldoutAttribute : Attribute { }

    // Native value and custom drawers run first; this replaces only the default composite foldout.
    [DrawerPriority(0, 0, 0.2)]
    internal sealed class SerNullableFoldoutDrawer : OdinAttributeDrawer<NullableFoldoutAttribute> {
        protected override void DrawPropertyLayout(GUIContent label) {
            if (!EditorGUIUtility.hierarchyMode || label == null || Property.Children.Count is 0 || Property.ChildResolver is ICollectionResolver) {
                CallNextDrawer(label);
                return;
            }
            var rect = EditorGUILayout.GetControlRect(false);
            var text = EditorGUI.IndentedRect(rect);
            var arrow = new Rect(text.x - 6, rect.y + 6, 4, 6);
            var enabled = GUI.enabled;
            GUI.enabled = true;
            if (GUI.Button(InspectorRects.Draw(new Rect(arrow.x, rect.y, rect.xMax - arrow.x, rect.height)), GUIContent.none, GUIStyle.none)) {
                Property.State.Expanded = !Property.State.Expanded;
                if (Event.current.alt) SetExpanded(Property, Property.State.Expanded);
            }
            GUI.enabled = enabled;
            EditorGUI.LabelField(rect, label);
            if (Event.current.type is EventType.Repaint) {
                arrow = InspectorRects.Draw(arrow);
                var color = EditorGUIUtility.isProSkin ? new Color(0.7f, 0.7f, 0.7f) : new Color(0.25f, 0.25f, 0.25f);
                color.a *= enabled ? 1 : 0.4f;
                var previous = Handles.color;
                Handles.color = color;
                if (Property.State.Expanded) Handles.DrawAAConvexPolygon(new Vector3(arrow.x, arrow.y), new Vector3(arrow.xMax, arrow.y), new Vector3(arrow.center.x, arrow.yMax));
                else Handles.DrawAAConvexPolygon(new Vector3(arrow.x, arrow.y), new Vector3(arrow.xMax, arrow.center.y), new Vector3(arrow.x, arrow.yMax));
                Handles.color = previous;
            }
            if (!Property.State.Expanded) return;
            EditorGUI.indentLevel++;
            foreach (var child in Property.Children) child.Draw(child.Label);
            EditorGUI.indentLevel--;

            static void SetExpanded(InspectorProperty property, bool expanded) {
                property.State.Expanded = expanded;
                foreach (var child in property.Children) SetExpanded(child, expanded);
            }
        }
    }
}