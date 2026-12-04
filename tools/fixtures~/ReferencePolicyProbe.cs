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
                    typeof(Sirenix.OdinInspector.Editor.Drawers.TypeFilterAttributeDrawer).GetMethod("AddResult", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(fixedPicker, new object[] { new object[] { typeof(FixedReward) } });
                    property.ValueEntry.ApplyChanges();
                }
                tree.ApplyChanges();
                Assert(target.Fixed is FixedReward { Amount: 0 } && target.FixedWrapped.Value is FixedReward { Amount: 0 } && target.FixedList[0] is FixedReward { Amount: 0 }, "real Odin picker creates parameter-only constructors for direct and wrapper fields");
                var wrapped = tree.GetPropertyAtPath(nameof(PolicyTarget.Wrapped)).Children[0];
                Assert(typeof(LeafPolicyAttribute).IsSubclassOf(typeof(ReferenceTypePolicyAttribute)), "consumer derives public policy contract");
                var editorFilter = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.GetName().Name == "RiseOn.Serializables.Editor").GetType("RiseOn.Serializables.Editor.ReferenceTypeFilter");
                var getError = editorFilter.GetMethod("GetError", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                var error = (string)getError.Invoke(null, new object[] { wrapped });
                Assert(error != null && error.Contains(wrapped.Path) && error.Contains(typeof(Item).FullName), "legacy error contains exact property path and type");
                Assert(getError.Invoke(null, new object[] { generic }) == null, "null value has no policy error");
                var menu = new GenericMenu();
                var drawers = wrapped.GetActiveDrawerChain().BakedDrawerArray;
                foreach (var drawer in drawers) {
                    if (!drawer.Initialized) drawer.Initialize(wrapped);
                    if (drawer is IDefinesGenericMenuItems provider) provider.PopulateGenericMenu(wrapped, menu);
                }
                var menuItems = (IEnumerable)typeof(GenericMenu).GetProperty("menuItems", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                var labels = menuItems.Cast<object>().Select(item => ((GUIContent)item.GetType().GetField("content").GetValue(item)).text).ToArray();
                Assert(!labels.Contains("Replace Type") && !labels.Contains("Change Type") && labels.Contains("Clear Reference"), "actual drawer menu has no unfiltered type route and offers clear");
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
                typeof(Sirenix.OdinInspector.Editor.Drawers.TypeFilterAttributeDrawer).GetMethod("AddResult", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(picker, new object[] { new object[] { typeof(DerivedCoin) } });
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
                var menuItems = (IEnumerable)typeof(GenericMenu).GetProperty("menuItems", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                var clear = menuItems.Cast<object>().Single(item => ((GUIContent)item.GetType().GetField("content").GetValue(item)).text == "Clear Reference");
                var callback = (GenericMenu.MenuFunction)clear.GetType().GetField("func").GetValue(clear);
                Undo.ClearAll();
                tree.RecordUndoForChanges = true;
                callback();
                var previous = Event.current;
                Event.current = new Event { type = EventType.Repaint };
                tree.InvokeDelayedActions();
                property.ValueEntry.ApplyChanges();
                property.Parent.ValueEntry.ApplyChanges();
                tree.ApplyChanges();
                Event.current = previous;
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

    public static void RunPicker() {
        try {
            // Batchmode has no GUIView; provide its bounds only for Odin's initial popup positioning.
            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            var bounds = typeof(Sirenix.Utilities.Editor.GUIHelper).GetField("GetEditorWindowRectGetter", flags | BindingFlags.Public);
            var previousBounds = bounds.GetValue(null);
            bounds.SetValue(null, (Func<Rect>)(() => new Rect(0, 0, 400, 400)));
            try {
                var target = ScriptableObject.CreateInstance<PolicyTarget>();
                target.Fixed = new FixedReward(9);
                target.FixedWarning = new FixedReward(17);
                AssetDatabase.CreateAsset(target, "Assets/picker.asset");
                AssetDatabase.SaveAssets();
                var before = File.ReadAllBytes("Assets/picker.asset");
                using (var tree = PropertyTree.Create(target)) {
                    tree.RecordUndoForChanges = true;
                    tree.UpdateTree();
                    var properties = new[] {
                        tree.GetPropertyAtPath(nameof(PolicyTarget.Fixed)),
                        tree.GetPropertyAtPath(nameof(PolicyTarget.FixedWrapped)).Children[0],
                        tree.GetPropertyAtPath(nameof(PolicyTarget.FixedList)).Children[0].Children[0].Children[0],
                        tree.GetPropertyAtPath(nameof(PolicyTarget.FixedIdeal)),
                        tree.GetPropertyAtPath(nameof(PolicyTarget.FixedFactory)),
                        tree.GetPropertyAtPath(nameof(PolicyTarget.FixedWarning))
                    };
                    foreach (var property in properties) {
                        Undo.ClearAll();
                        var oldValue = property.ValueEntry.WeakSmartValue;
                        var oldAmount = (oldValue as FixedReward)?.Amount;
                        var odinBefore = Resources.FindObjectsOfTypeAll<OdinEditorWindow>().ToHashSet();
                        DrawInput(property);
                        var opened = Resources.FindObjectsOfTypeAll<ChoiceSearchWindow>().Single();
                        Assert(opened != null, property.Path + " active drawer bridge opens ChoiceSearchWindow");
                        Assert(Resources.FindObjectsOfTypeAll<OdinEditorWindow>().All(odinBefore.Contains), property.Path + " bridge closes Odin popup");
                        var build = (Func<SearchNode>)typeof(ChoiceSearchWindow).GetField("build", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(opened);
                        var choices = build().Children;
                        Assert(choices.Count == 1 && Equals(choices[0].Data, typeof(FixedReward)), property.Path + " actual window contains only the allowed constructor-only type");
                        Assert(ReferenceEquals(property.ValueEntry.WeakSmartValue, oldValue), property.Path + " opening picker keeps existing instance");
                        typeof(SearchWindow).GetMethod("SelectItem", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(opened, new object[] { choices[0] });
                        FlushChanges(property);
                        Undo.FlushUndoRecordObjects();
                        var amount = property.Name switch { nameof(PolicyTarget.FixedFactory) => 37, nameof(PolicyTarget.FixedWarning) => 17, _ => 0 };
                        Assert(property.ValueEntry.WeakSmartValue is FixedReward reward && reward.Amount == amount, property.Path + " ChoiceSearchWindow callback respects instance creation settings");
                        opened.Close();
                        if (property.Name == nameof(PolicyTarget.Fixed)) {
                            Undo.PerformUndo();
                            Assert(target.Fixed is FixedReward { Amount: 9 } && oldAmount == 9, "Undo restores value replaced through ChoiceSearchWindow");
                            Undo.PerformRedo();
                            Assert(target.Fixed is FixedReward { Amount: 0 }, "Redo restores value selected through ChoiceSearchWindow");
                            tree.UpdateTree();
                        }
                    }
                }
                Assert(before.SequenceEqual(File.ReadAllBytes("Assets/picker.asset")), "picker interaction does not save disk before explicit save");
                EditorUtility.SetDirty(target);
                AssetDatabase.SaveAssets();
                Resources.UnloadAsset(target);
                target = AssetDatabase.LoadAssetAtPath<PolicyTarget>("Assets/picker.asset");
                Assert(target.Fixed is FixedReward { Amount: 0 } && target.FixedWrapped.Value is FixedReward { Amount: 0 }
                    && target.FixedList[0] is FixedReward { Amount: 0 } && target.FixedIdeal is FixedReward { Amount: 0 }
                    && target.FixedFactory is FixedReward { Amount: 37 } && target.FixedWarning is FixedReward { Amount: 17 }, "ChoiceSearchWindow values survive save and reload");
            } finally {
                bounds.SetValue(null, previousBounds);
            }
            File.WriteAllLines("../picker-results.txt", results);
            Debug.Log("PICKER_PASS " + results.Count);
            EditorApplication.Exit(0);
        } catch (Exception exception) {
            File.WriteAllText("../picker-results.txt", string.Join("\n", results) + "\n" + exception);
            Console.Error.WriteLine(exception);
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }

        static void FlushChanges(InspectorProperty property) {
            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            var stateType = typeof(GUIUtility).Assembly.GetType("UnityEngine.ObjectGUIState");
            using var state = (IDisposable)Activator.CreateInstance(stateType, true);
            typeof(GUIUtility).GetMethod("BeginContainer", flags).Invoke(null, new object[] { state });
            Event.current = new Event { type = EventType.Repaint };
            typeof(GUIUtility).GetMethod("BeginGUI", flags).Invoke(null, new object[] { 1, 123456, 0 });
            try {
                property.Tree.InvokeDelayedActions();
                property.ValueEntry.ApplyChanges();
                if (property.Parent?.ValueEntry != null) property.Parent.ValueEntry.ApplyChanges();
                property.Tree.ApplyChanges();
            } finally {
                typeof(GUIUtility).GetMethod("EndGUI", flags).Invoke(null, new object[] { 0 });
                typeof(GUIUtility).GetMethod("EndContainer", flags).Invoke(null, null);
            }
        }

        static void DrawInput(InspectorProperty property) {
            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            var stateType = typeof(GUIUtility).Assembly.GetType("UnityEngine.ObjectGUIState");
            using var state = (IDisposable)Activator.CreateInstance(stateType, true);
            var drawers = property.GetActiveDrawerChain().BakedDrawerArray;
            var index = Array.FindIndex(drawers, drawer => drawer is Sirenix.OdinInspector.Editor.Drawers.TypeFilterAttributeDrawer);
            var picker = drawers[index];
            try {
                foreach (var eventType in new[] { EventType.Layout, EventType.MouseDown }) {
                    typeof(GUIUtility).GetMethod("BeginContainer", flags).Invoke(null, new object[] { state });
                    Event.current = new Event { type = eventType, mousePosition = new Vector2(290, 9), button = 0 };
                    typeof(GUIUtility).GetMethod("BeginGUI", flags).Invoke(null, new object[] { 1, 123456, 1 });
                    try {
                        var cache = typeof(GUILayoutUtility).GetMethod("SelectIDList", flags).Invoke(null, new object[] { 123456, false });
                        cache.GetType().GetMethod("ResetCursor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(cache, null);
                        GUILayout.BeginArea(new Rect(0, 0, 400, 400));
                        if (eventType is EventType.MouseDown) {
                            var trigger = new PickerTrigger(picker);
                            trigger.Initialize(property);
                            drawers[index] = trigger;
                        }
                        property.Tree.BeginDraw(true);
                        property.Draw(null);
                        property.Tree.EndDraw();
                        GUILayout.EndArea();
                        if (eventType is EventType.Layout)
                            typeof(GUILayoutUtility).GetMethod("LayoutFromContainer", flags).Invoke(null, new object[] { 400f, 400f });
                    } finally {
                        typeof(GUIUtility).GetMethod("EndGUI", flags).Invoke(null, new object[] { 0 });
                        typeof(GUIUtility).GetMethod("EndContainer", flags).Invoke(null, null);
                    }
                }
            } finally {
                drawers[index] = picker;
            }
        }
    }

    // Trigger Odin's actual selector inside the active chain; batchmode cannot deliver a desktop click.
    [OdinDontRegister]
    private sealed class PickerTrigger : OdinDrawer {
        private readonly OdinDrawer picker;
        internal PickerTrigger(OdinDrawer picker) { this.picker = picker; }
        protected override void DrawPropertyLayout(GUIContent label) {
            picker.GetType().GetMethod("OpenSelector", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(picker, null);
        }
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