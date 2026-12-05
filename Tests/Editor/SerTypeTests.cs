using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using NUnit.Framework;
using RiseOn.Serializables.Editor;
using RiseOn.Utils.Editor.SearchWindow;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using System.Collections;
using Object = UnityEngine.Object;

namespace RiseOn.Serializables.Tests {
    public class SerTypeTests {
        [SetUp] public void Reset() { SerTypeCache.Reset(); }

        [TestCase(typeof(string))]
        [TestCase(typeof(int))]
        [TestCase(typeof(IDisposable))]
        [TestCase(typeof(DayOfWeek))]
        [TestCase(typeof(ReferenceTypePolicyAttribute))]
        [TestCase(typeof(SerTypeCache))]
        [TestCase(typeof(Dictionary<string, List<int>>))]
        [TestCase(typeof(Dictionary<string, List<int>>[]))]
        [TestCase(typeof(List<>))]
        [TestCase(typeof(Nested<int>.Inner<string>))]
        public void ResolveExactIdentity(Type type) {
            var value = new SerType(type);
            Assert.That(value.Type, Is.EqualTo(type));
            Assert.That(value.ToString(), Does.Not.Contain("Version="));
            Assert.That(Type.GetType(value.ToString()), Is.EqualTo(type));
            Assert.That(value.IsNull, Is.False);
            Assert.That(value.IsMissing, Is.False);
            Assert.That(value.Type, Is.SameAs(value.Type));
            SerTypeCache.Reset();
            Assert.That(value.Type, Is.EqualTo(type));
        }

        [UnityTest] public IEnumerator EnterPlayModeResetsCacheWithoutDomainReload() {
            var options = EditorSettings.enterPlayModeOptions;
            var enabled = EditorSettings.enterPlayModeOptionsEnabled;
            var cache = (System.Collections.IDictionary)typeof(SerTypeCache).GetField("types", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            SerTypeCache.Resolve("Sentinel", "", "Gone");
            Assert.That(cache.Count, Is.GreaterThan(0));
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            try {
                yield return new EnterPlayMode();
                Assert.That(cache.Count, Is.EqualTo(0));
                yield return new ExitPlayMode();
            } finally {
                EditorSettings.enterPlayModeOptions = options;
                EditorSettings.enterPlayModeOptionsEnabled = enabled;
            }
        }

        [Test] public void MissingAndEmptyKeepTheirStringsAndEquality() {
            var empty = default(SerType);
            Assert.That(empty.IsNull, Is.True);
            Assert.That(empty.IsMissing, Is.False);
            Assert.That(empty, Is.EqualTo(new SerType(null)));
            Assert.That(empty.GetHashCode(), Is.EqualTo(new SerType(null).GetHashCode()));
            foreach (var value in new[] { new SerType("Gone", "Old", "MissingAssembly"), new SerType("String", "System", ""), new SerType("String", "Wrong", "mscorlib"), new SerType("String", "System", "MSCORLIB"), new SerType("List`1[[broken", "System.Collections.Generic", "mscorlib") }) {
                var before = JsonUtility.ToJson(value);
                Assert.That(value.IsMissing, Is.True);
                Assert.That(value.Type, Is.Null);
                Assert.That(JsonUtility.ToJson(value), Is.EqualTo(before));
                Assert.That(value == JsonUtility.FromJson<SerType>(before), Is.True);
                Assert.That(value != default(SerType), Is.True);
            }
        }

        [Test] public void GenericContractIsUnconstrainedAndRejectsMismatch() {
            Assert.That(new SerType<int>(typeof(int)).Type, Is.EqualTo(typeof(int)));
            Assert.That(new SerType<IDisposable>(typeof(MemoryStream)).Type, Is.EqualTo(typeof(MemoryStream)));
            Assert.Throws<ArgumentException>(() => new SerType<IDisposable>(typeof(string)));
            var bad = JsonUtility.FromJson<SerType<IDisposable>>(JsonUtility.ToJson(new SerType(typeof(string))));
            Assert.That(bad.Type, Is.Null);
            Assert.That(bad.IsMissing, Is.True);
            SerType untyped = bad;
            Assert.That(untyped.Type, Is.EqualTo(typeof(string)));
            var a = new SerType<int>(typeof(int));
            Assert.That(a == new SerType<int>(typeof(int)), Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(new SerType<int>(typeof(int)).GetHashCode()));
        }

        [Test] public void MigrationZeroOneManyDeduplicatesAndMatchesNullExactly() {
            var source = new[] { typeof(MigrationA), typeof(MigrationB), typeof(WrongCase) };
            Assert.That(SerTypeCatalog.Migrations(new SerType("unknown", "", ""), typeof(object), null, source), Is.Empty);
            var identity = new SerType("Old", null, null);
            Assert.That(SerTypeCatalog.Migrations(identity, typeof(object), null, new[] { typeof(MigrationA) }), Is.EqualTo(new[] { typeof(MigrationA) }));
            Assert.That(SerTypeCatalog.Migrations(identity, typeof(object), null, source), Is.EquivalentTo(new[] { typeof(MigrationA), typeof(MigrationB) }));
            Assert.That(SerTypeCatalog.Migrations(new SerType(typeof(string)), typeof(object), null, source), Is.Empty);
            var policy = new AllowedReferenceTypesAttribute(typeof(object), typeof(MigrationA));
            Assert.That(SerTypeCatalog.Migrations(identity, typeof(object), policy, source), Is.EqualTo(new[] { typeof(MigrationA) }));
        }

        [Test] public void ScriptMatchingZeroOneManyExcludesNestedAndGeneric() {
            var source = new[] { typeof(First.Duplicate), typeof(Second.Duplicate), typeof(NestedDuplicate.Duplicate), typeof(Duplicate<>) };
            Assert.That(SerTypeCatalog.MatchScript(source, "Unknown", typeof(object), null), Is.Empty);
            Assert.That(SerTypeCatalog.MatchScript(source.Take(1), "Duplicate", typeof(object), null), Is.EqualTo(source.Take(1)));
            Assert.That(SerTypeCatalog.MatchScript(source, "Duplicate", typeof(object), null), Is.EquivalentTo(source.Take(2)));
            Assert.That(SerTypeCatalog.MatchScript(source, "Duplicate", typeof(IDisposable), null), Is.Empty);
            Assert.That(SerTypeCatalog.Choices(source.Take(2), false).Select(choice => choice.Path).Distinct().Count(), Is.EqualTo(2), "ambiguous script rows identify their namespace");
        }

        [Test] public void PickerIncludesSystemInterfaceEnumAbstractInternalAndFiltersGeneric() {
            var choices = SerTypeCatalog.Candidates(typeof(object), null);
            foreach (var type in new[] { typeof(string), typeof(int), typeof(IDisposable), typeof(DayOfWeek), typeof(ReferenceTypePolicyAttribute), typeof(SerTypeCache) })
                Assert.That(choices, Does.Contain(type), type.ToString());
            Assert.That(choices, Has.No.Member(typeof(List<>)));
            Assert.That(choices, Has.No.Member(typeof(List<int>)));
            Assert.That(SerTypeCatalog.Candidates(typeof(IEquatable<int>), null), Does.Contain(typeof(IEquatable<int>)));
            Assert.That(SerTypeCatalog.Candidates(typeof(IEquatable<int>), null), Does.Contain(typeof(int)));
            Assert.That(SerTypeCatalog.IsPlayerType(typeof(EditorWindow)), Is.False);
            Assert.That(SerTypeCatalog.IsPlayerType(typeof(List<EditorWindow>)), Is.False);
            Assert.That(SerTypeCatalog.CanPick(typeof(EditorWindow), typeof(object), null), Is.False);
            var policy = new AllowedReferenceTypesAttribute(typeof(object), typeof(IDisposable));
            Assert.That(ReferenceTypeFilter.Allows(typeof(MemoryStream), typeof(object), policy), Is.True);
            Assert.That(ReferenceTypeFilter.Allows(typeof(string), typeof(object), policy), Is.False);
            Assert.That(SerTypeCatalog.Candidates(typeof(object), policy).All(type => policy.Allows(type)), Is.True);
        }

        [Test] public void RealScriptDropUsesCompilationAssemblyForZeroOneMany() {
            const string Root = "Packages/com.riseon.serializables/";
            Assert.That(SerTypeCatalog.ScriptTypes(Root + "Runtime/SerType/SerType.Generic.cs", typeof(object), null), Is.Empty);
            Assert.That(SerTypeCatalog.ScriptTypes(Root + "Tests/Editor/SerTypeTests.cs", typeof(object), null), Is.EqualTo(new[] { typeof(SerTypeTests) }));
            Assert.That(SerTypeCatalog.ScriptTypes(Root + "Tests/Editor/ScriptEnum.cs", typeof(object), null), Is.EqualTo(new[] { typeof(ScriptEnum) }));
            Assert.That(SerTypeCatalog.ScriptTypes(Root + "Tests/Editor/IScriptContract.cs", typeof(object), null), Is.EqualTo(new[] { typeof(IScriptContract) }));
            var path = Root + "Tests/Editor/Duplicate.cs";
            Assert.That(SerTypeCatalog.ScriptTypes(path, typeof(object), null), Is.EquivalentTo(new[] { typeof(First.Duplicate), typeof(Second.Duplicate) }));
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            Assert.That(script, Is.Not.Null);
            Assert.That(SerTypeCatalog.Drop(new Object[] { script }, typeof(object), null).Length, Is.EqualTo(2));
            Assert.That(SerTypeCatalog.Script(typeof(SerTypeTests.Nested<int>.Inner<string>)), Is.EqualTo(AssetDatabase.LoadAssetAtPath<MonoScript>(Root + "Tests/Editor/SerTypeTests.cs")));
            Assert.That(SerTypeCatalog.Script(typeof(string)), Is.Null);
            Assert.That(SerTypeCatalog.Tooltip(new SerType(typeof(string))), Does.Contain("ping and open are unavailable"));
            Assert.That(SerTypeCatalog.Tooltip(new SerType("Gone", "Old", "OldAsm")), Does.Contain("unchanged"));
        }

        [Test] public void DropObjectAndGameObjectUseContractAndPolicy() {
            var gameObject = new GameObject("SerType test");
            try {
                Assert.That(SerTypeCatalog.Drop(new Object[] { gameObject }, typeof(object), null), Is.EqualTo(new[] { typeof(GameObject) }));
                Assert.That(SerTypeCatalog.Drop(new Object[] { gameObject }, typeof(Component), null), Is.EqualTo(new[] { typeof(Transform) }));
                Assert.That(SerTypeCatalog.Drop(new Object[] { gameObject }, typeof(IDisposable), null), Is.Empty);
                Assert.That(SerTypeCatalog.Drop(new Object[] { gameObject }, typeof(object), new AllowedReferenceTypesAttribute(typeof(object), typeof(Component))), Is.EqualTo(new[] { typeof(Transform) }));
            } finally { Object.DestroyImmediate(gameObject); }
        }

        [Test] public void YamlScannerSeparatesNestedListAndAdjacentObjects() {
            var yaml = "root:\n  a:\n    localName: Old\n    namespaceName: ''\n    assemblyName: OldAsm\n  b:\n    localName: Missing\n    child:\n      namespaceName: Other\n      assemblyName: Wrong\n  list:\n  - localName: String\n    namespaceName: System\n    assemblyName: mscorlib\n  - assemblyName: mscorlib\n    localName: Int32\n    namespaceName: System\n";
            var values = SerTypeLinker.Scan(yaml).ToArray();
            Assert.That(values.Length, Is.EqualTo(3));
            Assert.That(values[0].ToString(), Is.EqualTo("Old, OldAsm"));
            Assert.That(values[1].Type, Is.EqualTo(typeof(string)));
            Assert.That(values[2].Type, Is.EqualTo(typeof(int)));
        }

        [Test] public void YamlStringsDecodeAndGenericRoundTrips() {
            Assert.That(SerTypeLinker.Scalar("'O''Brien'"), Is.EqualTo("O'Brien"));
            Assert.That(SerTypeLinker.Scalar("\"A\\u0020B\\n\""), Is.EqualTo("A B\n"));
            var value = new SerType(typeof(Dictionary<string, List<int>>));
            var yaml = $"localName: {value.LocalName}\nnamespaceName: {value.NamespaceName}\nassemblyName: {value.AssemblyName}";
            Assert.That(SerTypeLinker.Scan(yaml).Single().Type, Is.EqualTo(value.Type));
            yaml = yaml.Replace(", ", ",\n  ");
            Assert.That(SerTypeLinker.Scan(yaml).Single().Type, Is.EqualTo(value.Type));
        }

        [Test] public void MissingGenericDisplayKeepsNestingAndArraySuffix() {
            var identity = new SerType(typeof(Nested<int>.Inner<List<string>>[]));
            Assert.That(identity.NamespaceName, Is.EqualTo(typeof(SerTypeTests).Namespace));
            Assert.That(SerTypeDisplay.Name(identity.LocalName, identity.NamespaceName), Is.EqualTo("SerTypeTests.Nested<int>.Inner<List<string>>[]"), identity.LocalName);
            Assert.That(SerTypeCatalog.Tooltip(new SerType(typeof(string)), incompatible: true), Does.Contain("incompatible"));
            Assert.That(new SerType("", "Partial", "").IsMissing, Is.True);
        }

        [Test] public void LinkXmlDeduplicatesAndPreservesGenericDefinitionArgumentsAndNestedType() {
            var xml = XDocument.Parse(SerTypeLinker.Xml(new[] { typeof(Nested<int>.Inner<string>), typeof(string), typeof(string) }));
            var types = xml.Descendants("type").ToArray();
            Assert.That(types.All(type => (string)type.Attribute("preserve") == "all"), Is.True);
            var names = types.Select(type => (string)type.Attribute("fullname")).ToArray();
            Assert.That(names, Does.Contain(typeof(Nested<>.Inner<>).FullName.Replace('+', '/')));
            Assert.That(names.Count(name => name == "System.String"), Is.EqualTo(1));
            Assert.That(names, Does.Contain("System.Int32"));
            Assert.That(SerTypeLinker.Xml(new[] { typeof(int), typeof(string) }), Is.EqualTo(SerTypeLinker.Xml(new[] { typeof(string), typeof(int) })));
        }

        [Test] public void OdinDrawerAndPolicyWorkForListRequiredAndMultiSelection() {
            var a = ScriptableObject.CreateInstance<DrawerTarget>();
            var b = ScriptableObject.CreateInstance<DrawerTarget>();
            a.Value = new(typeof(string)); b.Value = new(typeof(int));
            try {
                using var tree = PropertyTree.Create(new[] { a, b });
                tree.UpdateTree();
                tree.RecordUndoForChanges = true;
                var property = tree.GetPropertyAtPath(nameof(DrawerTarget.Value));
                Assert.That(property.GetAttribute<RequiredAttribute>(), Is.Not.Null);
                Assert.That(property.ValueEntry.WeakValues.Count, Is.EqualTo(2));
                Assert.That(property.GetActiveDrawerChain().BakedDrawerArray.Any(drawer => drawer is SerTypeDrawer), Is.True);
                var typed = tree.GetPropertyAtPath(nameof(DrawerTarget.Typed));
                Assert.That(typed.GetActiveDrawerChain().BakedDrawerArray.Any(drawer => drawer is SerTypeDrawer<IDisposable>), Is.True);
                Assert.That(ReferenceTypeFilter.FindPolicy(typed, typed.Info.Attributes, typeof(IDisposable)), Is.Not.Null);
                var list = tree.GetPropertyAtPath(nameof(DrawerTarget.Types));
                Assert.That(ReferenceTypeFilter.FindPolicy(list.Children[0], list.Children[0].Info.Attributes, typeof(object)), Is.Not.Null);
                Assert.That(ReferenceTypeFilter.FindPolicy(property, property.Info.Attributes, typeof(object)), Is.Null);
                Assert.That(JsonUtility.ToJson(a), Does.Contain("String"));
            } finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DrawerMigrationButtonMigratesOnlyMatchingTargetsAndSavesAllThreeKeys(bool multipleCandidates) {
            const string Folder = "Assets/SerTypeTestsTemp";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "SerTypeTestsTemp");
            var a = ScriptableObject.CreateInstance<DrawerTarget>();
            var b = ScriptableObject.CreateInstance<DrawerTarget>();
            var c = ScriptableObject.CreateInstance<DrawerTarget>();
            var legacy = new SerType(multipleCandidates ? "Old" : "Only", "", "");
            a.Value = legacy;
            b.Value = new SerType(typeof(int));
            c.Value = new SerType("Unrelated", "OldNamespace", "OldAssembly");
            AssetDatabase.CreateAsset(a, Folder + "/a.asset");
            AssetDatabase.CreateAsset(b, Folder + "/b.asset");
            AssetDatabase.CreateAsset(c, Folder + "/c.asset");
            try {
                using (var tree = PropertyTree.Create(new[] { a, b, c })) {
                    tree.UpdateTree();
                    tree.RecordUndoForChanges = true;
                    var property = tree.GetPropertyAtPath(nameof(DrawerTarget.Value));
                    Assert.That(property.ValueEntry.IsEditable, Is.True, "field editable");
                    Assert.That(SerTypeCatalog.Migrations(a.Value, typeof(object), null).Length, Is.EqualTo(multipleCandidates ? 2 : 1));
                    DrawInput(property);
                    if (multipleCandidates) {
                        var window = Resources.FindObjectsOfTypeAll<ChoiceSearchWindow>().Single();
                        try {
                            var build = (Func<SearchNode>)typeof(ChoiceSearchWindow).GetField("build", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                            var pending = new Stack<SearchNode>(build().Children);
                            var choices = new List<SearchNode>();
                            while (pending.Count > 0) {
                                var node = pending.Pop();
                                if (node.Data is Type) choices.Add(node);
                                if (node.Children != null) foreach (var child in node.Children) pending.Push(child);
                            }
                            Assert.That(choices.Select(node => node.Data), Is.EquivalentTo(new[] { typeof(MigrationA), typeof(MigrationB) }));
                            var selected = choices.Single(node => node.Data is Type type && type == typeof(MigrationA));
                            typeof(SearchWindow).GetMethod("SelectItem", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { selected });
                        } finally { window.Close(); }
                    } else {
                        Assert.That(Resources.FindObjectsOfTypeAll<ChoiceSearchWindow>(), Is.Empty, "one candidate migrates directly");
                    }
                    Flush(property);
                    Assert.That(((SerType)property.ValueEntry.WeakValues[0]).Type, Is.EqualTo(typeof(MigrationA)), "entry after migration");
                    Assert.That(a.Value.Type, Is.EqualTo(typeof(MigrationA)));
                    Assert.That(b.Value.Type, Is.EqualTo(typeof(int)));
                    Assert.That(c.Value, Is.EqualTo(new SerType("Unrelated", "OldNamespace", "OldAssembly")));
                    Undo.FlushUndoRecordObjects();
                    Undo.PerformUndo();
                    Assert.That(a.Value, Is.EqualTo(legacy), "Undo restores the missing identity");
                    Assert.That(b.Value.Type, Is.EqualTo(typeof(int)), "Undo keeps the resolved target");
                    Assert.That(c.Value.LocalName, Is.EqualTo("Unrelated"));
                    Undo.PerformRedo();
                    Assert.That(a.Value.Type, Is.EqualTo(typeof(MigrationA)));
                    Assert.That(b.Value.Type, Is.EqualTo(typeof(int)));
                }
                AssetDatabase.SaveAssets();
                var yaml = File.ReadAllText(Folder + "/a.asset");
                Assert.That(SerTypeLinker.Scan(yaml).First().Type, Is.EqualTo(typeof(MigrationA)), yaml);
                Assert.That(yaml, Does.Contain($"{nameof(SerType.localName)}: {a.Value.LocalName}"));
                Assert.That(yaml, Does.Contain($"{nameof(SerType.namespaceName)}: {a.Value.NamespaceName}"));
                Assert.That(yaml, Does.Contain($"{nameof(SerType.assemblyName)}: {a.Value.AssemblyName}"));
                Undo.ClearUndo(a); Undo.ClearUndo(b); Undo.ClearUndo(c);
                Resources.UnloadAsset(a); Resources.UnloadAsset(b); Resources.UnloadAsset(c);
                a = AssetDatabase.LoadAssetAtPath<DrawerTarget>(Folder + "/a.asset");
                b = AssetDatabase.LoadAssetAtPath<DrawerTarget>(Folder + "/b.asset");
                c = AssetDatabase.LoadAssetAtPath<DrawerTarget>(Folder + "/c.asset");
                Assert.That(a.Value.Type, Is.EqualTo(typeof(MigrationA)), "disk reload keeps the selected migration");
                Assert.That(b.Value.Type, Is.EqualTo(typeof(int)));
                Assert.That(c.Value.LocalName, Is.EqualTo("Unrelated"));
            } finally {
                foreach (var window in Resources.FindObjectsOfTypeAll<ChoiceSearchWindow>()) window.Close();
                AssetDatabase.DeleteAsset(Folder);
            }

            static void DrawInput(InspectorProperty property) {
                var flags = BindingFlags.NonPublic | BindingFlags.Static;
                var stateType = typeof(GUIUtility).Assembly.GetType("UnityEngine.ObjectGUIState");
                using var state = (IDisposable)Activator.CreateInstance(stateType, true);
                var previous = Event.current;
                try {
                    foreach (var eventType in new[] { EventType.Layout, EventType.MouseDown, EventType.MouseUp }) {
                        typeof(GUIUtility).GetMethod("BeginContainer", flags).Invoke(null, new object[] { state });
                        Event.current = new Event { type = eventType, button = 0 };
                        typeof(GUIUtility).GetMethod("BeginGUI", flags).Invoke(null, new object[] { 1, 123457, 1 });
                        try {
                            var cache = typeof(GUILayoutUtility).GetMethod("SelectIDList", flags).Invoke(null, new object[] { 123457, false });
                            cache.GetType().GetMethod("ResetCursor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(cache, null);
                            var clip = typeof(GUIUtility).Assembly.GetType("UnityEngine.GUIClip");
                            clip.GetMethod("Push", flags).Invoke(null, new object[] { new Rect(0, 0, 900, 600), Vector2.zero, Vector2.zero, false });
                            GUILayout.BeginArea(new Rect(0, 0, 900, 600));
                            property.Tree.BeginDraw(true);
                            // BeginGUI resets pointer coordinates in a synthetic container.
                            Event.current.mousePosition = new Vector2(830, 24);
                            property.Draw(null);
                            property.Tree.EndDraw();
                            GUILayout.EndArea();
                            clip.GetMethod("Pop", flags).Invoke(null, null);
                            if (eventType is EventType.Layout)
                                typeof(GUILayoutUtility).GetMethod("LayoutFromContainer", flags).Invoke(null, new object[] { 900f, 600f });
                        } finally {
                            typeof(GUIUtility).GetMethod("EndGUI", flags).Invoke(null, new object[] { 0 });
                            typeof(GUIUtility).GetMethod("EndContainer", flags).Invoke(null, null);
                        }
                    }
                } finally { Event.current = previous; }
            }

            static void Flush(InspectorProperty property) {
                var flags = BindingFlags.NonPublic | BindingFlags.Static;
                var stateType = typeof(GUIUtility).Assembly.GetType("UnityEngine.ObjectGUIState");
                using var state = (IDisposable)Activator.CreateInstance(stateType, true);
                var previous = Event.current;
                typeof(GUIUtility).GetMethod("BeginContainer", flags).Invoke(null, new object[] { state });
                Event.current = new Event { type = EventType.Repaint };
                typeof(GUIUtility).GetMethod("BeginGUI", flags).Invoke(null, new object[] { 1, 123456, 0 });
                try {
                    property.Tree.InvokeDelayedActions();
                    property.ValueEntry.ApplyChanges();
                    property.Tree.ApplyChanges();
                    property.Tree.UpdateTree();
                } finally {
                    typeof(GUIUtility).GetMethod("EndGUI", flags).Invoke(null, new object[] { 0 });
                    typeof(GUIUtility).GetMethod("EndContainer", flags).Invoke(null, null);
                    Event.current = previous;
                }
            }
        }

        [Test] public void ChoiceTooltipReachesActualWindowTreeWithoutRichTextTags() {
            var choice = new SearchChoice<int>("Folder/<color=red>Label", 1, tooltip: "Plain tooltip");
            var window = ScriptableObject.CreateInstance<ChoiceSearchWindow>();
            try {
                typeof(ChoiceSearchWindow).GetMethod("Prepare", BindingFlags.Instance | BindingFlags.NonPublic).MakeGenericMethod(typeof(int)).Invoke(window, new object[] { "Test", new[] { choice } });
                var build = (Func<SearchNode>)typeof(ChoiceSearchWindow).GetField("build", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                var node = build().Children.Single().Children.Single();
                Assert.That(node.Tooltip, Is.EqualTo("Plain tooltip"));
                Assert.That(node.Label, Does.Contain("<color=red>"));
            } finally { Object.DestroyImmediate(window); }
        }

        public class Nested<T> { public class Inner<TInner> { } }
        private class NestedDuplicate { public class Duplicate { } }
        private class Duplicate<T> { }
        [SerTypeMigrateFrom("Old", null, null), SerTypeMigrateFrom("Old", "", ""), SerTypeMigrateFrom("Only", "", "")] private class MigrationA { }
        [SerTypeMigrateFrom("Old", "", "")] private class MigrationB { }
        [SerTypeMigrateFrom("old", "", "")] private class WrongCase { }
    }

}