using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.ValueResolvers;
using Sirenix.Utilities;

namespace RiseOn.Serializables.Editor {
    internal static class ReferenceTypeFilter {
        internal static ReferenceTypePolicyAttribute FindPolicy(InspectorProperty property, IEnumerable<Attribute> attributes) {
            var declared = property.Info.TypeOfValue;
            for (var current = property; current != null; current = current.Parent) {
                var source = current == property ? attributes : current.Info.Attributes;
                foreach (var policy in source.OfType<ReferenceTypePolicyAttribute>()) {
                    if (policy.ReferenceType.IsAssignableFrom(declared)) return policy;
                }
            }

            return null;
        }

        // Odin resolves this expression in the property's own context on every enumeration.
        internal static IList GetCandidates(InspectorProperty property) {
            var rule = property.GetAttribute<ReferenceTypeFilterAttribute>();
            var declared = property.ValueEntry.BaseValueType;
            var offered = TypeRegistry.GetInstantiableInheritors(declared, false, false).AsEnumerable();
            var settings = property.GetAttribute<PolymorphicDrawerSettingsAttribute>();
            if (settings?.NonDefaultConstructorPreference is NonDefaultConstructorPreference.Exclude && string.IsNullOrEmpty(settings.CreateInstanceFunction))
                offered = offered.Where(type => type.GetConstructor(Type.EmptyTypes) != null).ToList();
            var candidates = offered.Where(type => Accepts(type, declared, rule)).ToList();
            if (rule.filter != null) {
                var resolver = ValueResolver.Get<object>(property, rule.filter.FilterGetter);
                if (resolver.HasError) throw new InvalidOperationException(resolver.ErrorMessage);
                var values = resolver.GetValue() as IEnumerable;
                if (resolver.HasError) throw new InvalidOperationException(resolver.ErrorMessage);
                if (values == null) throw new InvalidOperationException("The type filter must return a collection.");
                var allowed = new HashSet<Type>();
                foreach (var item in values) {
                    var value = item is IValueDropdownItem dropdown ? dropdown.GetValue() : item;
                    if (value is Type type) allowed.Add(type);
                    else if (value != null) allowed.Add(value.GetType());
                }

                candidates.RemoveAll(type => !allowed.Contains(type));
            }

            var choices = new List<ValueDropdownItem>();
            foreach (var type in candidates) choices.Add(new ValueDropdownItem(type.GetNiceName(), type));
            return choices;
        }

        internal static string GetError(InspectorProperty property) {
            var rule = property.GetAttribute<ReferenceTypeFilterAttribute>();
            if (rule == null) return null;
            var declared = property.ValueEntry.BaseValueType;
            foreach (var value in property.ValueEntry.WeakValues) {
                if (value != null && !Accepts(value.GetType(), declared, rule))
                    return $"{property.Path}: {value.GetType().FullName} is not allowed by the reference type policy. The stored value is unchanged.";
            }

            return null;
        }

        private static bool Accepts(Type type, Type declared, ReferenceTypeFilterAttribute rule) {
            return type != null && type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters
                   && !typeof(UnityEngine.Object).IsAssignableFrom(type) && type.IsDefined(typeof(SerializableAttribute), false)
                   && declared.IsAssignableFrom(type) && rule.policy.Allows(type)
                   && rule.generics?.GetDisabledReason(type) == null;
        }
    }
}