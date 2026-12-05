using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;

namespace RiseOn.Serializables.Editor {
    internal sealed class SerNullableValueProcessor<T> : OdinPropertyProcessor<SerNullable<T>> {
        public override void ProcessMemberProperties(List<InspectorPropertyInfo> propertyInfos) {
            var index = propertyInfos.FindIndex(info => info.PropertyName is nameof(SerNullable<T>.value));
            var storage = propertyInfos[index];
            var attributes = new List<Attribute>(storage.GetEditableAttributesList()) { new NullableFoldoutAttribute() };
            if (typeof(T) == typeof(string)) attributes.Add(new DisableContextMenuAttribute());
            var accessor = new GetterSetter<SerNullable<T>, T>(
                (ref SerNullable<T> owner) => owner.isNull ? default : owner.value,
                storage.IsEditable ? (ref SerNullable<T> owner, T value) => {
                    if (!owner.HasValue || !SerNullableEditor.CanEdit(Property.Children[nameof(SerNullable<T>.value)])) return;
                    // Odin applies every selected owner when one entry changes.
                    if (EqualityComparer<T>.Default.Equals(owner.isNull ? default : owner.value, value)) return;
                    owner = new SerNullable<T>(value);
                } : null);
            propertyInfos[index] = InspectorPropertyInfo.CreateValue(nameof(SerNullable<T>.value), storage.Order, storage.SerializationBackend, accessor, attributes);
            if (typeof(T) == typeof(string)) {
                // Field menus edit the semantic value; prefab commands belong to the wrapper's menu.
                propertyInfos.Add(InspectorPropertyInfo.CreateValue(nameof(SerNullable<T>.Value), storage.Order, SerializationBackend.None, accessor, new DisableContextMenuAttribute()));
            }
        }
    }
}