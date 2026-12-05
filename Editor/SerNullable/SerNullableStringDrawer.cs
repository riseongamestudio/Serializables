using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.Drawers;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Serializables.Editor {
    [DrawerPriority(1, 0, 0)]
    internal sealed class SerNullableStringDrawer : OdinValueDrawer<string> {
        protected override bool CanDrawValueProperty(InspectorProperty property) {
            return property.Name is nameof(SerNullable<string>.value) && property.Parent?.ValueEntry?.TypeOfValue == typeof(SerNullable<string>);
        }

        protected override void DrawPropertyLayout(GUIContent label) {
            // Route the field's context click to Odin before Unity's text editor consumes it.
            if (GUI.enabled && SerNullableEditor.CanEdit(Property.Parent)) {
                PropertyContextMenuDrawer.AddRightClickArea(Property.Parent.Children[nameof(SerNullable<string>.Value)], Property.LastDrawnValueRect);
            }
            var before = new string[ValueEntry.ValueCount];
            for (var i = 0; i < before.Length; i++) before[i] = ValueEntry.Values[i];
            EditorGUI.BeginChangeCheck();
            CallNextDrawer(label);
            if (EditorGUI.EndChangeCheck()) return;
            // Native string drawers display null as empty; repaint must not commit that coercion.
            for (var i = 0; i < before.Length; i++) {
                if (before[i] != ValueEntry.Values[i]) ValueEntry.Values.ForceSetValue(i, before[i]);
            }
        }
    }
}