using System;

namespace RiseOn.Serializables {
    /// <summary>Allows concrete types assignable to at least one listed type or marker interface within the reference contract.</summary>
    public sealed class AllowedReferenceTypesAttribute : ReferenceTypePolicyAttribute {
        private readonly Type[] types;

        public AllowedReferenceTypesAttribute(Type referenceType, params Type[] types) : base(referenceType) {
            if (types == null) throw new ArgumentNullException(nameof(types));
            foreach (var type in types) {
                if (type == null || type.ContainsGenericParameters)
                    throw new ArgumentException("Use closed types or marker interfaces.", nameof(types));
            }

            this.types = (Type[])types.Clone();
        }

        public override bool Allows(Type type) {
            if (type == null || !ReferenceType.IsAssignableFrom(type)) return false;
            foreach (var allowed in types) {
                if (allowed.IsAssignableFrom(type)) return true;
            }

            return false;
        }
    }
}