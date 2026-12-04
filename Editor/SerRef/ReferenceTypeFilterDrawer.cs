using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using RiseOn.Utils.Editor.SearchWindow;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.ValueResolvers;
using Sirenix.Utilities;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace RiseOn.Serializables.Editor {
    [DrawerPriority(0, 0, 4000)]
    internal sealed class ReferenceTypeFilterDrawer : OdinAttributeDrawer<ReferenceTypeFilterAttribute>, IDefinesGenericMenuItems {
        protected override void DrawPropertyLayout(GUIContent label) {
            var error = ReferenceTypeFilter.GetError(Property);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            var isInput = Event.current.type is EventType.MouseDown or EventType.MouseUp or EventType.KeyDown;
            var before = isInput ? new HashSet<OdinEditorWindow>(Resources.FindObjectsOfTypeAll<OdinEditorWindow>()) : null;
            var whole = EditorGUILayout.BeginVertical();
            CallNextDrawer(label);
            EditorGUILayout.EndVertical();
            if (!isInput) return;

            // Use the same input bridge as Utils' AllowGenerics drawer, with the field's filtered choices.
            foreach (var window in Resources.FindObjectsOfTypeAll<OdinEditorWindow>()) {
                if (before.Contains(window)) continue;
                var width = window.position.width;
                window.Close();
                OpenPicker(this, new Rect(whole.xMax - width, whole.y, width, EditorGUIUtility.singleLineHeight));
                return;
            }

            static void OpenPicker(ReferenceTypeFilterDrawer context, Rect field) {
                if (!context.Property.ValueEntry.IsEditable) return;
                var settings = context.Property.GetAttribute<PolymorphicDrawerSettingsAttribute>();
                if (settings?.ReadOnlyIfNotNullReference == true && context.Property.ValueEntry.WeakValues.Cast<object>().Any(value => value != null)) return;
                var choices = ReferenceTypeFilter.GetCandidates(context.Property).Cast<IValueDropdownItem>()
                    .Select(choice => new SearchChoice<Type>(choice.GetText(), (Type)choice.GetValue()));
                ChoiceSearchWindow.Open(field, context.Property.ValueEntry.BaseValueType.GetNiceName(), choices,
                    type => Assign(context.Property, type), selected: context.Property.ValueEntry.WeakSmartValue?.GetType());

                static void Assign(InspectorProperty property, Type type) {
                    // Revalidate when the callback runs; another edit may have changed the field's filter.
                    if (!ReferenceTypeFilter.GetCandidates(property).Cast<IValueDropdownItem>().Any(choice => Equals(choice.GetValue(), type)))
                        throw new InvalidOperationException($"{property.Path}: {type} is no longer an allowed reference type.");
                    property.Tree.DelayActionUntilRepaint(() => {
                        var values = new object[property.ValueEntry.WeakValues.Count];
                        for (var i = 0; i < values.Length; i++) values[i] = CreateValue(property, type, i);
                        property.RecordForUndo("Select reference type");
                        for (var i = 0; i < values.Length; i++) property.ValueEntry.WeakValues[i] = values[i];
                    });
                    InternalEditorUtility.RepaintAllViews();

                    static object CreateValue(InspectorProperty property, Type type, int index) {
                        var settings = property.GetAttribute<PolymorphicDrawerSettingsAttribute>();
                        if (!string.IsNullOrEmpty(settings?.CreateInstanceFunction)) {
                            var resolver = ValueResolver.Get<object>(property, settings.CreateInstanceFunction, new NamedValue("type", typeof(Type), type));
                            if (resolver.HasError) throw new InvalidOperationException(resolver.ErrorMessage);
                            var value = resolver.GetValue(index);
                            if (resolver.HasError) throw new InvalidOperationException(resolver.ErrorMessage);
                            if (value == null || value.GetType() != type) throw new InvalidOperationException($"{property.Path}: the instance factory must return {type}.");
                            return value;
                        }

                        if (type.GetConstructor(Type.EmptyTypes) != null) return Activator.CreateInstance(type);
                        var preference = settings?.NonDefaultConstructorPreference ?? NonDefaultConstructorPreference.PreferUninitialized;
                        if (preference is NonDefaultConstructorPreference.PreferUninitialized) return FormatterServices.GetUninitializedObject(type);
                        if (preference is NonDefaultConstructorPreference.LogWarning) {
                            Debug.LogWarning($"{property.Path}: {type} requires a non-default constructor. The stored value is unchanged.");
                            return property.ValueEntry.WeakValues[index];
                        }
                        if (preference is NonDefaultConstructorPreference.ConstructIdeal) {
                            var constructor = Sirenix.Utilities.TypeExtensions.FindIdealConstructor(type, BindingFlags.Public | BindingFlags.Instance);
                            if (constructor == null) throw new InvalidOperationException($"{property.Path}: {type} has no usable constructor.");
                            return constructor.Invoke(constructor.GetParameters().Select(parameter => parameter.HasDefaultValue ? parameter.DefaultValue
                                : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null).ToArray());
                        }

                        throw new InvalidOperationException($"{property.Path}: {type} requires a non-default constructor; creation is disabled by {preference}.");
                    }
                }
            }
        }

        public void PopulateGenericMenu(InspectorProperty property, GenericMenu genericMenu) {
            var label = new GUIContent("Clear Reference");
            if (!property.ValueEntry.IsEditable) {
                genericMenu.AddDisabledItem(label);
                return;
            }

            genericMenu.AddItem(label, false, () => property.Tree.DelayAction(() => {
                property.RecordForUndo("Clear reference");
                for (var i = 0; i < property.ValueEntry.WeakValues.Count; i++) property.ValueEntry.WeakValues[i] = null;
            }));
        }
    }
}