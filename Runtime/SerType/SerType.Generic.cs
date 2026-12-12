using System;
using UnityEngine;

namespace RiseOn.Serializables {
    /// <summary>A serialized type identity. Missing identities are retained until explicitly replaced.</summary>
    [Serializable]
    public struct SerType<T> : IEquatable<SerType<T>> {
        [SerializeField] internal string localName;
        [SerializeField] internal string namespaceName;
        [SerializeField] internal string assemblyName;
        [SerializeField] internal string typeShape;

        public string LocalName => localName ?? string.Empty;
        public string NamespaceName => namespaceName ?? string.Empty;
        public string AssemblyName => assemblyName ?? string.Empty;
        public Type Type { get {
            var type = SerTypeCache.Resolve(LocalName, NamespaceName, AssemblyName, typeShape);
            return type is not null && typeof(T).IsAssignableFrom(type) ? type : null;
        } }
        public bool IsNull => Type is null;
        public bool IsMissing => (LocalName.Length is > 0 || NamespaceName.Length is > 0 || AssemblyName.Length is > 0) && IsNull;

        public SerType(Type type) {
            if (type is not null && !typeof(T).IsAssignableFrom(type)) throw new ArgumentException($"{type} is not assignable to {typeof(T)}.", nameof(type));
            SerTypeCache.Split(type, out localName, out namespaceName, out assemblyName);
            typeShape = SerTypeCache.Encode(type);
        }

        internal SerType(string localName, string namespaceName, string assemblyName, string typeShape = null) {
            this.localName = localName;
            this.namespaceName = namespaceName;
            this.assemblyName = assemblyName;
            this.typeShape = typeShape;
        }

        public bool Equals(SerType<T> other) => LocalName == other.LocalName && NamespaceName == other.NamespaceName && AssemblyName == other.AssemblyName;
        public override bool Equals(object obj) => obj is SerType<T> other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(LocalName, NamespaceName, AssemblyName);
        public override string ToString() => string.IsNullOrEmpty(LocalName) ? string.Empty : (NamespaceName.Length is 0 ? LocalName : NamespaceName + "." + LocalName) + ", " + AssemblyName;
        public static bool operator ==(SerType<T> left, SerType<T> right) => left.Equals(right);
        public static bool operator !=(SerType<T> left, SerType<T> right) => !left.Equals(right);
        public static implicit operator SerType(SerType<T> value) => new(value.localName, value.namespaceName, value.assemblyName, value.typeShape);
    }
}