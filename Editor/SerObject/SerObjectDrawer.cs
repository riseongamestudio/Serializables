using System;
using RiseOn.Utils.Editor;
using RiseOn.Utils.Editor.SearchWindow;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiseOn.Serializables.Editor {
    public class SerObjectDrawer<TValue> : OdinValueDrawer<SerObject<TValue>>, IDisposable where TValue : class {
        private const float PickButtonWidth = 19;

        private GameObject            rootPrefab;
        private bool                  allowSceneObjects;
        private SerializedProperty    unityValueProp;
        private InlineEditorImitator  inlineEditorImitator;
        private InlineEditorAttribute inlineEditorAttr;
        private RequiredAttribute     requiredAttr;

        protected override void Initialize() {
            var targetObj = Property.Tree.WeakTargets[0] as Object;
            var valueProp = Property.Children[nameof(SerObject<TValue>.value)];

            rootPrefab           = targetObj.GetRootPrefab();
            allowSceneObjects    = !EditorUtility.IsPersistent(targetObj);
            unityValueProp       = Property.Tree.UnitySerializedObject?.FindProperty(valueProp.UnityPropertyPath);
            inlineEditorImitator = new InlineEditorImitator(typeof(TValue) == typeof(GameObject), wrapper => ((SerObject<TValue>)wrapper).value);
            inlineEditorAttr     = valueProp.GetAttribute<InlineEditorAttribute>();
            requiredAttr         = valueProp.GetAttribute<RequiredAttribute>();

            if (inlineEditorAttr is { ExpandedHasValue: true }) Property.State.Expanded = true;
        }

        protected override void DrawPropertyLayout(GUIContent label) {
            if (!DrawMismatchBoxIfNeeded(this)) DrawRequiredBoxIfNeeded(this);

            if (inlineEditorAttr == null) DrawStandardField(this, EditorGUILayout.GetControlRect(hasLabel: false), label);
            else inlineEditorImitator.DrawLayout(Property, ValueEntry, inlineEditorAttr, label ?? Property.Label ?? GUIContent.none, (position, content) => DrawStandardField(this, position, content));

            static void DrawStandardField(SerObjectDrawer<TValue> context, Rect position, GUIContent label) {
                HandlePickButton(context, position);

                var newLabel = context.unityValueProp == null ? label : EditorGUI.BeginProperty(position, label, context.unityValueProp);
                // Control identity must survive Layout's dummy rect and the later input rect.
                var controlName = $"RiseOn.SerObjectField.{GUIUtility.GetControlID(FocusType.Passive)}";
                GUI.SetNextControlName(controlName);
                var evt = Event.current;
                if (GUI.enabled && context.ValueEntry.IsEditable && GUI.GetNameOfFocusedControl() == controlName && IsPickerActivation(evt)) {
                    evt.Use();
                    ObjectSearchWindow.Open(btnRect: position, title: typeof(TValue).Name,
                        onSelected: node => ApplyNewValue(context, node.Data as TValue), filterType: typeof(TValue),
                        rootPrefab: context.rootPrefab, allowSceneObjects: context.allowSceneObjects, current: context.ValueEntry.SmartValue.value);
                    if (context.unityValueProp != null) EditorGUI.EndProperty();
                    return;
                }
                EditorGUI.BeginChangeCheck();

                var newValue = SirenixEditorFields.UnityObjectField(
                    position
                  , label == null ? null : newLabel
                  , context.ValueEntry.SmartValue.value
                  , typeof(TValue)
                  , context.allowSceneObjects);

                if (EditorGUI.EndChangeCheck()) ApplyNewValue(context, newValue as TValue);
                if (context.unityValueProp != null) EditorGUI.EndProperty();

                static bool IsPickerActivation(Event evt) =>
                    evt.type is EventType.KeyDown && evt.keyCode is KeyCode.Space or KeyCode.Return or KeyCode.KeypadEnter;

                static void HandlePickButton(SerObjectDrawer<TValue> context, Rect position) {
                    var buttonRect = InspectorRects.Draw(new Rect(position.xMax - PickButtonWidth, position.y, PickButtonWidth, position.height));

                    var evt = Event.current;
                    if (GUI.enabled && context.ValueEntry.IsEditable && evt.type is EventType.MouseDown
                     && evt.button == 0
                     && buttonRect.Contains(evt.mousePosition)) {
                        evt.Use();

                        ObjectSearchWindow.Open(
                            btnRect: buttonRect
                          , title: typeof(TValue).Name
                          , onSelected: node => ApplyNewValue(context, node.Data as TValue)
                          , filterType: typeof(TValue)
                          , rootPrefab: context.rootPrefab
                          , allowSceneObjects: context.allowSceneObjects
                          , current: context.ValueEntry.SmartValue.value
                        );
                    }
                }
            }

            static bool DrawMismatchBoxIfNeeded(SerObjectDrawer<TValue> context) {
                foreach (var weakValue in context.ValueEntry.WeakValues) {
                    if (weakValue is not SerObject<TValue> serObj) continue;
                    if (serObj.value == null) continue;   // empty or destroyed, which is the required box's job
                    if (serObj.value is TValue) continue;

                    HelpBoxUtils.Draw($"{serObj.value.GetType().Name} is not a {typeof(TValue).Name}. Left over from an older type, and it reads as null at runtime.", MessageType.Error);

                    return true;
                }

                return false;
            }

            static void DrawRequiredBoxIfNeeded(SerObjectDrawer<TValue> context) {
                if (context.requiredAttr == null) return;
                if (!HasMissingRequiredValue(context)) return;

                var message = string.IsNullOrEmpty(context.requiredAttr.ErrorMessage)
                    ? $"{context.Property.NiceName} is required."
                    : context.requiredAttr.ErrorMessage;

                HelpBoxUtils.Draw(message, (MessageType) context.requiredAttr.MessageType);

                static bool HasMissingRequiredValue(SerObjectDrawer<TValue> context) {
                    // Note: must go through IsNull (Unity's == overload). A pattern like { value: null }
                    // compares by reference and misses Unity's fake-null objects.
                    foreach (var value in context.ValueEntry.WeakValues) {
                        if (value is SerObject<TValue> { IsNull: true }) return true;
                    }

                    return false;
                }
            }

            static void ApplyNewValue(SerObjectDrawer<TValue> context, TValue newValue) {
                if (!GUI.enabled || !context.ValueEntry.IsEditable) return;
                if (context.unityValueProp != null) {
                    context.unityValueProp.objectReferenceValue = newValue as Object;
                    context.unityValueProp.serializedObject.ApplyModifiedProperties();
                    context.Property.Tree.UpdateTree();
                    return;
                }

                context.Property.RecordForUndo("Select object");
                context.ValueEntry.SmartValue = new SerObject<TValue>(newValue);
                context.ValueEntry.ApplyChanges();
                context.Property.Tree.ApplyChanges();
            }
        }

        public void Dispose() {
            inlineEditorImitator?.Dispose();
        }
    }
}