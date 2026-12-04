using System;

namespace RiseOn.Serializables {
    /// <summary>
    /// Restricts managed references declared as <see cref="ReferenceType"/> or a derived contract, including descendants of the attributed field.<br/>
    /// A nearer matching policy overrides an ancestor policy; inspection never changes existing values.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true)]
    public abstract class ReferenceTypePolicyAttribute : Attribute {
        public Type ReferenceType { get; }

        protected ReferenceTypePolicyAttribute(Type referenceType) {
            if (referenceType == null) throw new ArgumentNullException(nameof(referenceType));
            if ((!referenceType.IsClass && !referenceType.IsInterface) || referenceType.ContainsGenericParameters)
                throw new ArgumentException("Use a closed reference type or interface.", nameof(referenceType));

            ReferenceType = referenceType;
        }

        /// <summary>Checks the policy; the Inspector separately checks assignability and managed-reference serialization.</summary>
        public abstract bool Allows(Type type);
    }
}