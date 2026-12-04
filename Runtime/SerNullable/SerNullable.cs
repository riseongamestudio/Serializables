using System;
using System.Collections.Generic;
using RiseOn.Utils;
using UnityEngine;

namespace RiseOn.Serializables {
    /// <summary>An optional override; a present reference may explicitly contain null.</summary>
    [Serializable]
    [ForwardAttributesTo(nameof(value))]
    public struct SerNullable<T> : IEquatable<SerNullable<T>> {
        [SerializeField] internal bool hasValue;
        [SerializeField] internal T value;
        // Retain a disabled override, including default(T), across serialization.
        [SerializeField] internal bool initialized;
        // Unity reconstructs inline null references; retain an explicit null override separately.
        [SerializeField] internal bool isNull;

        public readonly bool HasValue => hasValue;
        public readonly T Value => hasValue ? isNull ? default : value : throw new InvalidOperationException("The optional value is empty.");

        public SerNullable(T value) {
            hasValue = true;
            initialized = true;
            isNull = value is null;
            this.value = value;
        }

        public readonly T GetValueOrDefault(T fallback = default) => hasValue ? Value : fallback;
        public readonly bool Equals(SerNullable<T> other) => hasValue == other.hasValue && (!hasValue || EqualityComparer<T>.Default.Equals(Value, other.Value));
        public override readonly bool Equals(object obj) => obj is SerNullable<T> other && Equals(other);
        public override readonly int GetHashCode() => hasValue ? HashCode.Combine(true, Value) : 0;
        public static implicit operator SerNullable<T>(T value) => new(value);
        public static explicit operator T(SerNullable<T> value) => value.Value;
        public static bool operator ==(SerNullable<T> left, SerNullable<T> right) => left.Equals(right);
        public static bool operator !=(SerNullable<T> left, SerNullable<T> right) => !left.Equals(right);
    }

    public static class SerNullable {
        public static SerNullable<T> FromNullable<T>(T? value) where T : struct => value.HasValue ? new SerNullable<T>(value.Value) : default;
        public static T? ToNullable<T>(this SerNullable<T> value) where T : struct => value.HasValue ? value.Value : null;
    }
}