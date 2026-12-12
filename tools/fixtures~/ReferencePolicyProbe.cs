using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RiseOn.Utils.Editor.SearchWindow;
using PolicyFixture;
using RiseOn.Serializables;
using RiseOn.Utils;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.OdinInspector.Editor.ValueResolvers;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

public static class ReferencePolicyProbe {
    private static readonly List<string> results = new();

    public static void Run() {
        try {
            var target = ScriptableObject.CreateInstance<PolicyTarget>();
            target.Direct = new Branch { Child = new(new Branch { Child = new(new Item()), Unrelated = new Other() }), Override = new Item() };
            target.Wrapped = new(new Item { Id = "legacy" });
            target.List.Add(new Coin { Amount = 7 });
            target.List.Add(new Item { Id = "old-list" });
            target.Separate = new Coin();
            target.Unrestricted = new Item();
            AssetDatabase.CreateAsset(target, "Assets/policy.asset");
            AssetDatabase.SaveAssets();
            var before = File.ReadAllBytes("Assets/policy.asset");
            using (var tree = PropertyTree.Create(target)) {
                tree.UpdateTree();
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.Direct)), typeof(Branch), typeof(Coin), typeof(DerivedCoin));
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.Wrapped)).Children[0], typeof(Coin), typeof(DerivedCoin));
                var items = tree.GetPropertyAtPath(nameof(PolicyTarget.List)).Children[0];
                Assert(items.ChildResolver is ICollectionResolver, "ListSerRef resolver exposes collection");
                Check(items.Children[0].Children[0], typeof(Branch), typeof(Coin), typeof(DerivedCoin));
                Check(items.Children[1].Children[0], typeof(Branch), typeof(Coin), typeof(DerivedCoin));
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.Separate)), typeof(Item));
                Assert(tree.GetPropertyAtPath(nameof(PolicyTarget.Unrestricted)).GetAttribute<TypeFilterAttribute>() == null, "unrestricted field has no policy filter");
                var child = tree.GetPropertyAtPath(nameof(PolicyTarget.Direct)).Children[nameof(Branch.Child)].Children[0];
                Check(child, typeof(Branch), typeof(Coin), typeof(DerivedCoin));
                Check(child.Children[nameof(Branch.Child)].Children[0], typeof(Branch), typeof(Coin), typeof(DerivedCoin));
                Assert(child.Children[nameof(Branch.Unrelated)].GetAttribute<TypeFilterAttribute>() == null, "unrelated contract is unchanged");
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.Direct)).Children[nameof(Branch.Override)], typeof(Item));
                var generic = tree.GetPropertyAtPath(nameof(PolicyTarget.Generic));
                Check(generic, typeof(Coin), typeof(DerivedCoin));
                Assert(generic.GetAttribute<AllowGenericsAttribute>() == null, "generic builder cannot bypass policy");
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.Custom)), typeof(Coin), typeof(DerivedCoin));
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.Intersection)), typeof(DerivedCoin));
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.DirectList)).Children[0], typeof(Coin), typeof(DerivedCoin));
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.FixedExcluded)));
                var fixedProperties = new[] {
                    tree.GetPropertyAtPath(nameof(PolicyTarget.Fixed)),
                    tree.GetPropertyAtPath(nameof(PolicyTarget.FixedWrapped)).Children[0],
                    tree.GetPropertyAtPath(nameof(PolicyTarget.FixedList)).Children[0].Children[0].Children[0]
                };
                foreach (var property in fixedProperties) {
                    Check(property, typeof(FixedReward));
                    var fixedPicker = property.GetActiveDrawerChain().BakedDrawerArray.OfType<Sirenix.OdinInspector.Editor.Drawers.TypeFilterAttributeDrawer>().Single();
                    if (!fixedPicker.Initialized) fixedPicker.Initialize(property);
                    RiseOn.Serializables.Editor.ReferenceTypeFilterDrawer.Assign(property, typeof(FixedReward));
                    FlushChanges(property);
                    property.ValueEntry.ApplyChanges();
                }
                tree.ApplyChanges();
                Assert(target.Fixed is FixedReward { Amount: 0 } && target.FixedWrapped.Value is FixedReward { Amount: 0 } && target.FixedList[0] is FixedReward { Amount: 0 }, "real Odin picker creates parameter-only constructors for direct and wrapper fields");
                var wrapped = tree.GetPropertyAtPath(nameof(PolicyTarget.Wrapped)).Children[0];
                Assert(typeof(LeafPolicyAttribute).IsSubclassOf(typeof(ReferenceTypePolicyAttribute)), "consumer derives public policy contract");
                var error = RiseOn.Serializables.Editor.ReferenceTypeFilter.GetError(wrapped);
                Assert(error != null && error.Contains(wrapped.Path) && error.Contains(typeof(Item).FullName), "legacy error contains exact property path and type");
                Assert(RiseOn.Serializables.Editor.ReferenceTypeFilter.GetError(generic) == null, "null value has no policy error");
                var menu = new GenericMenu();
                var drawers = wrapped.GetActiveDrawerChain().BakedDrawerArray;
                foreach (var drawer in drawers) {
                    if (!drawer.Initialized) drawer.Initialize(wrapped);
                    if (drawer is IDefinesGenericMenuItems provider) provider.PopulateGenericMenu(wrapped, menu);
                }
                Assert(menu.GetItemCount() > 0, "public drawer menu adds the clear action");
                Assert(wrapped.GetAttribute<HideReplaceTypeAttribute>() != null && wrapped.GetAttribute<HideReferenceObjectPickerAttribute>() != null, "policy suppresses unfiltered picker routes");
                ((ICollectionResolver)items.ChildResolver).QueueAdd(new object[] { new SerRef<IReward>() });
                ((IApplyableResolver)items.ChildResolver).ApplyChanges();
                tree.InvokeDelayedActions();
                tree.ApplyChanges();
                tree.UpdateTree();
                items = tree.GetPropertyAtPath(nameof(PolicyTarget.List)).Children[0];
                Check(items.Children[2].Children[0], typeof(Branch), typeof(Coin), typeof(DerivedCoin));
                var added = items.Children[2].Children[0];
                var picker = added.GetActiveDrawerChain().BakedDrawerArray.OfType<Sirenix.OdinInspector.Editor.Drawers.TypeFilterAttributeDrawer>().Single();
                if (!picker.Initialized) picker.Initialize(added);
                RiseOn.Serializables.Editor.ReferenceTypeFilterDrawer.Assign(added, typeof(DerivedCoin));
                FlushChanges(added);
                added.ValueEntry.ApplyChanges();
                tree.ApplyChanges();
                Assert(target.List[2] is DerivedCoin, "picker value entry writes added item");
                Assert(target.Wrapped.Value is Item { Id: "legacy" } && target.List[1] is Item { Id: "old-list" }, "invalid legacy data remains intact");
            }
            Assert(before.SequenceEqual(File.ReadAllBytes("Assets/policy.asset")), "resolver and candidate enumeration do not save or alter disk");
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
            var serialized = new SerializedObject(target);
            Undo.ClearAll();
            Undo.RecordObject(target, "Policy test replacement");
            serialized.FindProperty(nameof(PolicyTarget.Direct)).managedReferenceValue = new Coin { Amount = 19 };
            serialized.ApplyModifiedProperties();
            Undo.FlushUndoRecordObjects();
            Assert(target.Direct is Coin { Amount: 19 }, "replace through Unity serialization");
            Undo.PerformUndo();
            Assert(target.Direct is Branch, "Undo restores tree and legacy nested data");
            Undo.PerformRedo();
            Assert(target.Direct is Coin { Amount: 19 }, "Redo restores selected type");
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
            Resources.UnloadAsset(target);
            target = AssetDatabase.LoadAssetAtPath<PolicyTarget>("Assets/policy.asset");
            Assert(target.Fixed is FixedReward { Amount: 0 } && target.FixedWrapped.Value is FixedReward { Amount: 0 } && target.FixedList[0] is FixedReward { Amount: 0 }, "save and reload preserves parameter-only constructor values");
            Assert(target.Direct is Coin { Amount: 19 } && target.Wrapped.Value is Item { Id: "legacy" } && target.List[2] is DerivedCoin, "save and reload preserves selected and invalid values");
            using (var tree = PropertyTree.Create(target)) {
                tree.UpdateTree();
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.Direct)), typeof(Branch), typeof(Coin), typeof(DerivedCoin));
                Check(tree.GetPropertyAtPath(nameof(PolicyTarget.Separate)), typeof(Item));
            }
            using (var tree = PropertyTree.Create(target)) {
                tree.UpdateTree();
                var property = tree.GetPropertyAtPath(nameof(PolicyTarget.Wrapped)).Children[0];
                var menu = new GenericMenu();
                foreach (var drawer in property.GetActiveDrawerChain().BakedDrawerArray) {
                    if (!drawer.Initialized) drawer.Initialize(property);
                    if (drawer is IDefinesGenericMenuItems provider) provider.PopulateGenericMenu(property, menu);
                }
                Undo.ClearAll();
                tree.RecordUndoForChanges = true;
                RiseOn.Serializables.Editor.ReferenceTypeFilterDrawer.Clear(property);
                FlushChanges(property);
                Undo.FlushUndoRecordObjects();
                Assert(target.Wrapped.IsNull, "Clear Reference callback clears stored wrapper value");
                Undo.PerformUndo();
                Assert(target.Wrapped.Value is Item { Id: "legacy" }, "Undo restores value cleared by actual menu callback");
            }
            File.WriteAllLines("../policy-results.txt", results);
            Debug.Log("POLICY_PASS " + results.Count);
            EditorApplication.Exit(0);
        } catch (Exception exception) {
            File.WriteAllText("../policy-results.txt", string.Join("\n", results) + "\n" + exception);
            Console.Error.WriteLine(exception);
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }

        static void Check(InspectorProperty property, params Type[] expected) {
            var attribute = property.GetAttribute<TypeFilterAttribute>();
            Assert(attribute != null, property.Path + " has picker filter");
            var resolver = ValueResolver.Get<object>(property, attribute.FilterGetter);
            Assert(!resolver.HasError, property.Path + " resolver: " + resolver.ErrorMessage);
            var values = (IEnumerable)resolver.GetValue();
            Assert(!resolver.HasError, property.Path + " enumeration: " + resolver.ErrorMessage);
            var choices = values.Cast<IValueDropdownItem>().ToArray();

            var types = choices.Select(choice => choice.GetValue()).OfType<Type>().ToArray();
            Assert(types.ToHashSet().SetEquals(expected), property.Path + " candidates: " + string.Join(",", types.Select(type => type.Name)));
            Assert(property.GetAttribute<HideReplaceTypeAttribute>() != null, property.Path + " hides unfiltered Replace Type");
            Assert(property.GetAttribute<HideReferenceObjectPickerAttribute>() != null, property.Path + " hides unfiltered reference picker");
        }
    }

    // This fixture exercises the pack's typed completion hook. It makes no claim
    // about dependency-private selector state; native input has a separate UI gate.
    public static void RunPicker() {
        try {
            var target = ScriptableObject.CreateInstance<PolicyTarget>();
            target.Fixed = new FixedReward(9);
            target.FixedWarning = new FixedReward(17);
            using var tree = PropertyTree.Create(target);
            tree.RecordUndoForChanges = true;
            var properties = new[] {
                tree.GetPropertyAtPath(nameof(PolicyTarget.Fixed)),
                tree.GetPropertyAtPath(nameof(PolicyTarget.FixedWrapped)).Children[0],
                tree.GetPropertyAtPath(nameof(PolicyTarget.FixedList)).Children[0].Children[0].Children[0],
                tree.GetPropertyAtPath(nameof(PolicyTarget.FixedIdeal)),
                tree.GetPropertyAtPath(nameof(PolicyTarget.FixedFactory)),
                tree.GetPropertyAtPath(nameof(PolicyTarget.FixedWarning))
            };
            foreach (var property in properties) {
                var choices = RiseOn.Serializables.Editor.ReferenceTypeFilter.GetCandidates(property).Cast<IValueDropdownItem>().ToArray();
                Assert(choices.Length == 1 && Equals(choices[0].GetValue(), typeof(FixedReward)), property.Path + " offers only the allowed type");
                var before = EditorJsonUtility.ToJson(target);
                RiseOn.Serializables.Editor.ReferenceTypeFilterDrawer.Assign(property, typeof(FixedReward));
                Assert(EditorJsonUtility.ToJson(target) == before, "completion is deferred to the real repaint");
                FlushChanges(property);
                var amount = property.Name switch { nameof(PolicyTarget.FixedFactory) => 37, nameof(PolicyTarget.FixedWarning) => 17, _ => 0 };
                Assert(property.ValueEntry.WeakSmartValue is FixedReward reward && reward.Amount == amount, property.Path + " respects creation settings");
                Undo.FlushUndoRecordObjects();
                if (property.Name == nameof(PolicyTarget.Fixed)) {
                    Undo.PerformUndo(); Assert(target.Fixed is FixedReward { Amount: 9 }, "Undo restores previous instance data");
                    Undo.PerformRedo(); Assert(target.Fixed is FixedReward { Amount: 0 }, "Redo restores the selected value");
                    tree.UpdateTree();
                }
            }
            File.WriteAllLines("../picker-results.txt", results);
            Debug.Log("PICKER_PASS " + results.Count);
            UnityEngine.Object.DestroyImmediate(target);
            EditorApplication.Exit(0);
        } catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
    }

    private static void FlushChanges(InspectorProperty property) {
        var window = ScriptableObject.CreateInstance<PolicyGuiWindow>();
        var invoked = false;
        window.Draw = () => {
            if (invoked || Event.current.type is not EventType.Repaint) return;
            invoked = true;
            property.Tree.InvokeDelayedActions();
            property.ValueEntry.ApplyChanges();
            if (property.Parent?.ValueEntry != null) property.Parent.ValueEntry.ApplyChanges();
            property.Tree.ApplyChanges();
            property.Tree.UpdateTree();
        };
        try {
            window.ShowUtility();
            window.SendEvent(new Event { type = EventType.Layout });
            window.SendEvent(new Event { type = EventType.Repaint });
            Assert(invoked, "public EditorWindow repaint was delivered");
        } finally { window.Draw = null; window.Close(); }
    }

    public static void CompilePlayers() {
        try {
            foreach (var buildTarget in new[] { BuildTarget.Android, BuildTarget.iOS }) {
                var folder = "../Player-" + buildTarget;
                Directory.CreateDirectory(folder);
                var result = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings {
                    target = buildTarget,
                    group = BuildPipeline.GetBuildTargetGroup(buildTarget)
                }, folder);
                Assert(result.assemblies.Any(path => Path.GetFileName(path) == "RiseOn.Serializables.dll"), buildTarget + " package compiles");
                Assert(result.assemblies.Any(path => Path.GetFileName(path) == "Assembly-CSharp.dll"), buildTarget + " consumer compiles");
                File.WriteAllLines(folder + "/assemblies.txt", result.assemblies);
            }
            File.WriteAllLines("../player-results.txt", results);
            EditorApplication.Exit(0);
        } catch (Exception exception) {
            Console.Error.WriteLine(exception);
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void Assert(bool condition, string message) {
        if (!condition) throw new InvalidOperationException(message);
        results.Add("PASS " + message);
    }
}
internal sealed class PolicyGuiWindow : EditorWindow {
    internal Action Draw { get; set; }
    private void OnGUI() => Draw?.Invoke();
}