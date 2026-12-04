using UnityEngine;

namespace RiseOn.Serializables.PlayModeTests {
    public class SerNullablePrefabHost : MonoBehaviour {
        public SerNullable<float> gain;
        public SerNullable<string> text;
    }
}