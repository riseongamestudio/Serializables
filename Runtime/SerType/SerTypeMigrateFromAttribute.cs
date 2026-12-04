using System;
using System.Diagnostics;

namespace RiseOn.Serializables {
    /// <summary>Offers an explicit Inspector migration from an exact serialized type identity.</summary>
    [Conditional("UNITY_EDITOR")]
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Enum | AttributeTargets.Delegate, AllowMultiple = true, Inherited = false)]
    public sealed class SerTypeMigrateFromAttribute : Attribute {
        public string LocalName { get; }
        public string NamespaceName { get; }
        public string AssemblyName { get; }

        public SerTypeMigrateFromAttribute(string localName, string namespaceName, string assemblyName) {
            LocalName = localName ?? string.Empty;
            NamespaceName = namespaceName ?? string.Empty;
            AssemblyName = assemblyName ?? string.Empty;
        }
    }
}