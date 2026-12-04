using System;
using UnityEngine;

namespace RiseOn.Serializables {
    /// <summary>A serialized type identity. Missing identities are retained until explicitly replaced.</summary>
    [Serializable]
    public struct SerType : IEquatable<SerType> {
        [SerializeField] internal string localName;
        [SerializeField] internal string namespaceName;
        [SerializeField] internal string assemblyName;

        public string LocalName => localName ?? string.Empty;
        public string NamespaceName => namespaceName ?? string.Empty;
        public string AssemblyName => assemblyName ?? string.Empty;
        public Type Type { get {
            var type = SerTypeCache.Resolve(LocalName, NamespaceName, AssemblyName);
            return type;
        } }
        public bool IsNull => Type == null;
        public bool IsMissing => (LocalName.Length > 0 || NamespaceName.Length > 0 || AssemblyName.Length > 0) && IsNull;

        public SerType(Type type) {
            
            SerTypeCache.Split(type, out localName, out namespaceName, out assemblyName);
        }

        internal SerType(string localName, string namespaceName, string assemblyName) {
            this.localName = localName;
            this.namespaceName = namespaceName;
            this.assemblyName = assemblyName;
        }

        public bool Equals(SerType other) => LocalName == other.LocalName && NamespaceName == other.NamespaceName && AssemblyName == other.AssemblyName;
        public override bool Equals(object obj) => obj is SerType other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(LocalName, NamespaceName, AssemblyName);
        public override string ToString() => string.IsNullOrEmpty(LocalName) ? string.Empty : (NamespaceName.Length is 0 ? LocalName : NamespaceName + "." + LocalName) + ", " + AssemblyName;
        public static bool operator ==(SerType left, SerType right) => left.Equals(right);
        public static bool operator !=(SerType left, SerType right) => !left.Equals(right);

    }
}