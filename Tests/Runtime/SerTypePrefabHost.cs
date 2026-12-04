using System.Collections.Generic;
using UnityEngine;

namespace RiseOn.Serializables.PlayModeTests {
    public class SerTypePrefabHost : MonoBehaviour {
        public SerType selected;
        public List<SerType> types = new();
    }
}