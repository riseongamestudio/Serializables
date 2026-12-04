using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiseOn.Serializables.Tests {
    [Serializable] internal class NullableConfiguration {
        public int count;
        public List<int> limits = new();
    }

    internal class NullableTarget : ScriptableObject {
        public float inherited = 0.75f;
        public string source = "Audio defaults";
        [InheritedValue(nameof(inherited), "$source")] public SerNullable<float> gain;
        public SerNullable<string> text;
        public SerNullable<Vector3> vector;
        public SerNullable<List<int>> list;
        public SerNullable<int[]> array;
        public SerNullable<NullableConfiguration> configuration;
        public List<SerNullable<int>> elements = new() { default, new SerNullable<int>(4) };
    }

}