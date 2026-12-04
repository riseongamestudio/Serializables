using System;

namespace RiseOn.Serializables {
    /// <summary>Resolves an inherited value and its source using Odin member names or expressions.</summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public sealed class InheritedValueAttribute : Attribute {
        public string Value { get; }
        public string Source { get; }

        public InheritedValueAttribute(string value, string source) {
            Value = value;
            Source = source;
        }
    }
}