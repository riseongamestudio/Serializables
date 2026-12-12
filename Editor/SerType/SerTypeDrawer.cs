using System;
using System.Linq;
using RiseOn.Utils.Editor;
using RiseOn.Utils.Editor.SearchWindow;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace RiseOn.Serializables.Editor {
    internal sealed class SerTypeDrawer : SerTypeDrawerBase<SerType> {
        protected override Type Contract => typeof(object);
        protected override SerType Identity(SerType value) => value;
        protected override SerType Create(Type type) => new(type);
        protected override Type Resolve(SerType value) => value.Type;
    }

    internal sealed class SerTypeDrawer<T> : SerTypeDrawerBase<SerType<T>> {
        protected override Type Contract => typeof(T);
        protected override SerType Identity(SerType<T> value) => value;
        protected override SerType<T> Create(Type type) => new(type);
        protected override Type Resolve(SerType<T> value) => value.Type;
    }

    internal abstract class SerTypeDrawerBase<TValue> : OdinValueDrawer<TValue>, IDefinesGenericMenuItems where TValue : struct {
        protected abstract Type Contract { get; }
        protected abstract SerType Identity(TValue value);
        protected abstract TValue Create(Type type);
        protected abstract Type Resolve(TValue value);
        private static GUIStyle valueStyle;
        private static GUIStyle ValueStyle => valueStyle ??= new GUIStyle(EditorStyles.objectField) { clipping = TextClipping.Ellipsis };
        private ReferenceTypePolicyAttribute Policy => ReferenceTypeFilter.FindPolicy(Property, Property.Info.Attributes, Contract);

        protected override void DrawPropertyLayout(GUIContent label) {
            var values = ValueEntry.Values.ToArray();
            var value = Identity(ValueEntry.SmartValue);
            var type = Resolve(ValueEntry.SmartValue);
            var mixed = values.Any(item => !Identity(item).Equals(value));
            var migrations = values.Select(Identity).Where(item => item.IsMissing)
                .SelectMany(item => SerTypeCatalog.Migrations(item, Contract, Policy)).Distinct().ToArray();
            if (migrations.Length > 0) {
                if (HelpBoxUtils.Draw("Migration available:\n" + string.Join("\n", migrations.Select(item => item.FullName + " « " + item.Assembly.GetName().Name)),
                        MessageType.Info, new GUIContent("Migrate"), ValueEntry.IsEditable)) {
                    if (migrations.Length is 1) Migrate(this, migrations[0]);
                    else ChoiceSearchWindow.Open(GUILayoutUtility.GetLastRect(), "Migrate", SerTypeCatalog.Choices(migrations, false), selected => Migrate(this, selected));
                }
            }
            if (values.Any(item => Resolve(item) != null && !SerTypeCatalog.IsPlayerType(Resolve(item))))
                HelpBoxUtils.Draw("This type is only available in the Editor. The build will not find it.", MessageType.Warning);
            if (values.Any(item => Resolve(item) != null && !ReferenceTypeFilter.Allows(Resolve(item), Contract, Policy)))
                HelpBoxUtils.Draw("The stored type is not allowed by the reference type policy. Select a permitted type to replace it.", MessageType.Error);
            var required = Property.GetAttribute<RequiredAttribute>();
            if (required != null && values.Any(item => Resolve(item) == null))
                HelpBoxUtils.Draw(string.IsNullOrEmpty(required.ErrorMessage) ? $"{Property.NiceName} is required." : required.ErrorMessage, (MessageType)required.MessageType);

            var rect = EditorGUILayout.GetControlRect(label != null);
            var serialized = Property.Tree.UnitySerializedObject?.FindProperty(Property.UnityPropertyPath);
            if (serialized != null) label = EditorGUI.BeginProperty(rect, label ?? GUIContent.none, serialized);
            if (label != null) rect = EditorGUI.PrefixLabel(rect, label);
            rect = InspectorRects.Whole(rect);
            var pick = InspectorRects.Draw(new Rect(rect.xMax - 19, rect.y, 19, rect.height));
            var field = InspectorRects.Draw(new Rect(rect.x, rect.y, Mathf.Max(0, rect.width - 19), rect.height));
            var control = GUIUtility.GetControlID(FocusType.Keyboard, rect);
            var oldMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = mixed;
            var color = GUI.color;
            if (!mixed && (value.IsMissing || value.Type != null && type == null)) GUI.color = new Color(1, 0.45f, 0.45f);
            var text = mixed ? "—" : type != null ? type.GetNiceName() : value.LocalName.Length is 0 && !value.IsMissing ? $"None ({(Contract == typeof(object) ? "Type" : Contract.GetNiceName())})" : SerTypeDisplay.Name(value.LocalName, value.NamespaceName);
            GUI.Box(field, new GUIContent(text, SerTypeCatalog.Tooltip(value, type, type == null && value.Type != null)), ValueStyle);
            GUI.color = color;
            using (new EditorGUI.DisabledScope(!ValueEntry.IsEditable)) {
                if (GUI.Button(pick, new GUIContent(string.Empty, "Select type"), GUI.skin.GetStyle("ObjectFieldButton"))) Pick(this, rect);
            }
            EditorGUI.showMixedValue = oldMixed;

            var evt = Event.current;
            if (GUI.enabled && ValueEntry.IsEditable && rect.Contains(evt.mousePosition)) {
                if (evt.type is EventType.DragUpdated or EventType.DragPerform) {
                    var dropped = SerTypeCatalog.Drop(DragAndDrop.objectReferences, Contract, Policy);
                    DragAndDrop.visualMode = dropped.Length is 0 ? DragAndDropVisualMode.Rejected : DragAndDropVisualMode.Link;
                    if (evt.type is EventType.DragPerform && dropped.Length > 0) {
                        DragAndDrop.AcceptDrag();
                        if (dropped.Length is 1) Assign(dropped[0]);
                        else ChoiceSearchWindow.Open(rect, "Select dropped type", SerTypeCatalog.Choices(dropped, false), Assign);
                    }
                    evt.Use();
                } else if (evt.type is EventType.MouseDown && evt.button is 0 && field.Contains(evt.mousePosition) && !mixed) {
                    GUIUtility.keyboardControl = control;
                    var script = SerTypeCatalog.Script(type);
                    if (script != null) {
                        if (evt.clickCount > 1) AssetDatabase.OpenAsset(script);
                        else EditorGUIUtility.PingObject(script);
                    }
                    evt.Use();
                } else if (evt.type is EventType.KeyDown && GUIUtility.keyboardControl == control && evt.keyCode is KeyCode.Delete or KeyCode.Backspace) {
                    Assign(null);
                    evt.Use();
                } else if (evt.type is EventType.KeyDown && GUIUtility.keyboardControl == control && evt.keyCode is KeyCode.Return or KeyCode.Space) {
                    Pick(this, rect);
                    evt.Use();
                }
            }
            if (serialized != null) EditorGUI.EndProperty();



            static void Pick(SerTypeDrawerBase<TValue> context, Rect rect) {
                var choices = new[] { SearchChoice<Type>.None($"None ({(context.Contract == typeof(object) ? "Type" : context.Contract.GetNiceName())})") }
                    .Concat(SerTypeCatalog.Choices(SerTypeCatalog.Candidates(context.Contract, context.Policy), true));
                ChoiceSearchWindow.Open(rect, "Select type", choices, context.Assign, selected: context.Resolve(context.ValueEntry.SmartValue));
            }
        }

        internal static void Migrate(SerTypeDrawerBase<TValue> context, Type type) {
            if (!context.ValueEntry.IsEditable) return;
            context.Property.Tree.DelayActionUntilRepaint(() => {
                if (!context.ValueEntry.IsEditable) return;
                context.Property.RecordForUndo("Migrate type");
                for (var i = 0; i < context.ValueEntry.Values.Count; i++) {
                    if (SerTypeCatalog.Migrations(context.Identity(context.ValueEntry.Values[i]), context.Contract, context.Policy).Contains(type)) context.ValueEntry.Values[i] = context.Create(type);
                }
            });
            InternalEditorUtility.RepaintAllViews();
        }

        private void Assign(Type type) {
            if (!ValueEntry.IsEditable) return;
            if (type != null && !ReferenceTypeFilter.Allows(type, Contract, Policy)) throw new InvalidOperationException("The selected type is no longer allowed by this field's policy.");
            Property.Tree.DelayActionUntilRepaint(() => {
                if (!ValueEntry.IsEditable) return;
                if (type != null && !ReferenceTypeFilter.Allows(type, Contract, Policy)) throw new InvalidOperationException("The selected type is no longer allowed by this field's policy.");
                Property.RecordForUndo("Select type");
                for (var i = 0; i < ValueEntry.Values.Count; i++) ValueEntry.Values[i] = Create(type);
            });
            InternalEditorUtility.RepaintAllViews();
        }

        public void PopulateGenericMenu(InspectorProperty property, GenericMenu menu) {
            var value = Identity(ValueEntry.SmartValue);
            menu.AddItem(new GUIContent("Copy/Local Name"), false, () => EditorGUIUtility.systemCopyBuffer = value.LocalName);
            menu.AddItem(new GUIContent("Copy/Namespace"), false, () => EditorGUIUtility.systemCopyBuffer = value.NamespaceName);
            menu.AddItem(new GUIContent("Copy/Assembly"), false, () => EditorGUIUtility.systemCopyBuffer = value.AssemblyName);
            menu.AddItem(new GUIContent("Copy/Assembly Qualified Name"), false, () => EditorGUIUtility.systemCopyBuffer = value.ToString());
            if (ValueEntry.IsEditable) menu.AddItem(new GUIContent("Clear Type"), false, () => Assign(null));
            else menu.AddDisabledItem(new GUIContent("Clear Type"));
        }
    }
}