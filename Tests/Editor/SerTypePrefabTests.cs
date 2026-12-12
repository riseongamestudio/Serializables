using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RiseOn.Serializables.Editor;
using RiseOn.Serializables.PlayModeTests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RiseOn.Serializables.Tests {
    [EditorResources]
    public class SerTypePrefabTests {
        private string folder;
        private SerializationMode mode;
        private Scene scene;
        private SceneSetup[] sceneSetup;

        [SetUp] public void Setup() {
            mode = EditorSettings.serializationMode;
            EditorSettings.serializationMode = SerializationMode.ForceText;
            folder = "Assets/SerTypePrefabTests-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            sceneSetup = EditorSceneManager.GetSceneManagerSetup();
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown] public void Cleanup() {
            if (sceneSetup.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(sceneSetup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(folder);
            EditorSettings.serializationMode = mode;
        }

        [TestCase(nameof(SerType.localName), false)]
        [TestCase(nameof(SerType.namespaceName), false)]
        [TestCase(nameof(SerType.assemblyName), false)]
        [TestCase(nameof(SerType.localName), true)]
        [TestCase(nameof(SerType.namespaceName), true)]
        [TestCase(nameof(SerType.assemblyName), true)]
        public void SingleStringOverrideReachesLinkXml(string key, bool inScene) {
            var expected = new SerType(typeof(string));
            var before = new SerType(key is nameof(SerType.localName) ? "Gone" : expected.LocalName,
                key is nameof(SerType.namespaceName) ? "Gone" : expected.NamespaceName,
                key is nameof(SerType.assemblyName) ? "Gone" : expected.AssemblyName);
            var prefab = CreateBase(before);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var host = instance.GetComponent<SerTypePrefabHost>();
            host.selected = expected;
            PrefabUtility.RecordPrefabInstancePropertyModifications(host);
            var path = folder + (inScene ? "/Override.unity" : "/Variant.prefab");
            if (inScene) EditorSceneManager.SaveScene(scene, path);
            else { PrefabUtility.SaveAsPrefabAsset(instance, path); Object.DestroyImmediate(instance); }
            var yaml = File.ReadAllText(path);
            Assert.That(yaml, Does.Contain("propertyPath: selected." + key));
            foreach (var other in new[] { nameof(SerType.localName), nameof(SerType.namespaceName), nameof(SerType.assemblyName) }.Where(other => other != key))
                Assert.That(yaml, Does.Not.Contain("propertyPath: selected." + other));
            Assert.That(SerTypeLinker.Scan(yaml).Select(value => value.Type), Has.No.Member(typeof(string)));
            Assert.That(SerTypeLinker.ScanOverrides(yaml), Does.Contain(expected));
            AssertLinkContains(typeof(string));
        }

        [Test] public void LayeredVariantsAndSceneComposeInheritedPartsAndListIndices() {
            var prefab = CreateBase(new SerType("String", "OldNamespace", "OldAssembly"), new SerType(typeof(string)), new SerType(typeof(int)));
            var first = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var host = first.GetComponent<SerTypePrefabHost>();
            host.selected = new SerType("String", "System", "OldAssembly");
            host.types[0] = new SerType(typeof(double));
            PrefabUtility.RecordPrefabInstancePropertyModifications(host);
            prefab = PrefabUtility.SaveAsPrefabAsset(first, folder + "/First.prefab");
            Object.DestroyImmediate(first);
            var second = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            host = second.GetComponent<SerTypePrefabHost>();
            host.selected = new SerType(typeof(string));
            host.types[1] = new SerType(typeof(long));
            host.types.Add(new SerType(typeof(List<int>)));
            PrefabUtility.RecordPrefabInstancePropertyModifications(host);
            prefab = PrefabUtility.SaveAsPrefabAsset(second, folder + "/Second.prefab");
            Object.DestroyImmediate(second);
            var variantPath = folder + "/Second.prefab";
            var values = SerTypeLinker.ScanOverrides(File.ReadAllText(variantPath)).ToArray();
            Assert.That(values.Select(value => value.Type), Is.EquivalentTo(new[] { typeof(string), typeof(long), typeof(List<int>) }));
            var third = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            host = third.GetComponent<SerTypePrefabHost>();
            host.selected = new SerType(typeof(DateTime));
            host.types[0] = new SerType(typeof(decimal));
            PrefabUtility.RecordPrefabInstancePropertyModifications(host);
            var scenePath = folder + "/Layered.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            values = SerTypeLinker.ScanOverrides(File.ReadAllText(scenePath)).ToArray();
            Assert.That(values.Select(value => value.Type), Is.EquivalentTo(new[] { typeof(DateTime), typeof(decimal) }));
            AssertLinkContains(typeof(string), typeof(long), typeof(List<>), typeof(int), typeof(DateTime), typeof(decimal));
        }

        [Test] public void NestedPrefabAndRepeatedTargetsStayIndependent() {
            var child = CreateBase(new SerType("String", "System", "WrongAssembly"));
            var outer = EditorResourcesAttribute.Keep(new GameObject("Outer"));
            SceneManager.MoveGameObjectToScene(outer, scene);
            for (var i = 0; i < 2; i++) {
                var nested = (GameObject)PrefabUtility.InstantiatePrefab(child, scene);
                nested.transform.SetParent(outer.transform);
                var host = nested.GetComponent<SerTypePrefabHost>();
                host.selected = new SerType("String", "System", i is 0 ? "mscorlib" : "StillWrong");
                PrefabUtility.RecordPrefabInstancePropertyModifications(host);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(outer, folder + "/Outer.prefab");
            Object.DestroyImmediate(outer);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var hosts = instance.GetComponentsInChildren<SerTypePrefabHost>();
            hosts[0].selected = new SerType(typeof(int));
            hosts[1].selected = new SerType("DateTime", "System", "StillWrong");
            foreach (var host in hosts) PrefabUtility.RecordPrefabInstancePropertyModifications(host);
            var path = folder + "/Nested.unity";
            EditorSceneManager.SaveScene(scene, path);
            var values = SerTypeLinker.ScanOverrides(File.ReadAllText(path)).ToArray();
            Assert.That(values, Is.EquivalentTo(new[] { hosts[0].selected, hosts[1].selected }));
            Assert.That(values.Select(value => value.Type), Has.No.Member(typeof(DateTime)), "never mix strings between targets");
            AssertLinkContains(typeof(string), typeof(int));
        }

        private GameObject CreateBase(SerType selected, params SerType[] values) {
            var source = EditorResourcesAttribute.Keep(new GameObject("Base"));
            SceneManager.MoveGameObjectToScene(source, scene);
            var host = source.AddComponent<SerTypePrefabHost>();
            host.selected = selected;
            host.types.AddRange(values);
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, folder + "/Base.prefab");
            Object.DestroyImmediate(source);
            return prefab;
        }

        private void AssertLinkContains(params Type[] types) {
            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(path => path, File.ReadAllBytes);
            var count = SceneManager.sceneCount;
            var active = SceneManager.GetActiveScene();
            var xml = File.ReadAllText(new SerTypeLinker().GenerateAdditionalLinkXmlFile(null, null));
            foreach (var type in types) Assert.That(xml, Does.Contain("fullname=\"" + type.FullName + "\""));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(count));
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(active));
            foreach (var file in files) Assert.That(File.ReadAllBytes(file.Key), Is.EqualTo(file.Value), file.Key);
        }
    }
}