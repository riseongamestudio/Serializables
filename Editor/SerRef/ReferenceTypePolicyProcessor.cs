using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Utils;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;

namespace RiseOn.Serializables.Editor {
    // Run after type attributes and wrapper forwarding, so AllowGenerics cannot bypass the policy.
    [ResolverPriority(-10000)]
    internal sealed class ReferenceTypePolicyProcessor : OdinAttributeProcessor {
        public override bool CanProcessSelfAttributes(InspectorProperty property) {
            return property.Info.SerializationBackend == SerializationBackend.UnityPolymorphic;
        }

        public override void ProcessSelfAttributes(InspectorProperty property, List<Attribute> attributes) {
            var policy = ReferenceTypeFilter.FindPolicy(property, attributes);
            if (policy == null) return;

            var filter = attributes.OfType<TypeFilterAttribute>().FirstOrDefault();
            var generics = attributes.OfType<AllowGenericsAttribute>().FirstOrDefault();
            attributes.RemoveAll(attribute => attribute is TypeFilterAttribute or AllowGenericsAttribute);
            attributes.Add(new ReferenceTypeFilterAttribute(policy, filter, generics));
            attributes.Add(new TypeFilterAttribute($"@{typeof(ReferenceTypeFilter).FullName}.{nameof(ReferenceTypeFilter.GetCandidates)}($property)"));
            attributes.Add(new HideReferenceObjectPickerAttribute());
            attributes.Add(new HideReplaceTypeAttribute());
        }
    }

    internal sealed class ReferenceTypeFilterAttribute : Attribute {
        internal readonly ReferenceTypePolicyAttribute policy;
        internal readonly TypeFilterAttribute filter;
        internal readonly AllowGenericsAttribute generics;

        internal ReferenceTypeFilterAttribute(ReferenceTypePolicyAttribute policy, TypeFilterAttribute filter, AllowGenericsAttribute generics) {
            this.policy = policy;
            this.filter = filter;
            this.generics = generics;
        }
    }
}