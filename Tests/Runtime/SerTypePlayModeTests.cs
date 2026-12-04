using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Serializables.PlayModeTests {
    public class SerTypePlayModeTests {
        [UnityTest] public IEnumerator ResolveGenericAndMissingAfterAFrame() {
            var type = new SerType<IEnumerable<int>>(typeof(List<int>));
            var missing = JsonUtility.FromJson<SerType>("{\"localName\":\"Missing\",\"namespaceName\":\"Old\",\"assemblyName\":\"Gone\"}");
            var json = JsonUtility.ToJson(missing);
            Assert.That(type.Type, Is.EqualTo(typeof(List<int>)));
            Assert.That(missing.IsMissing, Is.True);
            yield return null;
            Assert.That(type.Type, Is.EqualTo(typeof(List<int>)));
            Assert.That(missing.Type, Is.Null);
            Assert.That(JsonUtility.ToJson(missing), Is.EqualTo(json));
        }
    }
}