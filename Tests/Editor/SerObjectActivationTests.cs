using System.Collections;
using System.Linq;
using NUnit.Framework;
using RiseOn.Utils.Editor.SearchWindow;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RiseOn.Serializables.Tests {
    [EditorResources]
    public sealed class SerObjectActivationTests {
        [UnityTest]
        public IEnumerator LayoutAndInputKeepEachFieldsKeyboardIdentity() {
            var host = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<SerObjectActivationHost>());
            using var tree = EditorResourcesAttribute.Tree(EditorResourcesAttribute.Serialized(host));
            var window = EditorResourcesAttribute.Keep(ScriptableObject.CreateInstance<PublicGuiWindow>());
            var marker = EditorResourcesAttribute.Keep(new GameObject("Before picker"));
            var before = Resources.FindObjectsOfTypeAll<EditorWindow>();
            var focused = string.Empty;
            window.Draw = () => {
                tree.BeginDraw(true);
                try {
                    tree.GetPropertyAtPath(nameof(SerObjectActivationHost.first)).Draw();
                    tree.GetPropertyAtPath(nameof(SerObjectActivationHost.second)).Draw();
                } finally { tree.EndDraw(); }
                focused = GUI.GetNameOfFocusedControl();
            };
            window.ShowUtility(); window.Focus();
            try {
                foreach (var width in new[] { 340, 700 }) foreach (var name in new[] { nameof(SerObjectActivationHost.first), nameof(SerObjectActivationHost.second) }) {
                    window.position = new Rect(40, 40, width, 180);
                    var property = tree.GetPropertyAtPath(name);
                    foreach (var key in new[] { KeyCode.None, KeyCode.Return, KeyCode.Space }) {
                        for (var frame = 0; frame < 8; frame++) { window.Repaint(); yield return null; }
                        var rect = property.LastDrawnValueRect;
                        var bytes = EditorJsonUtility.ToJson(host);
                        Undo.IncrementCurrentGroup();
                        Undo.RegisterCompleteObjectUndo(marker, "Before picker sentinel");
                        marker.name = "Sentinel changed"; Undo.FlushUndoRecordObjects();
                        var point = new Vector2(rect.xMax - (key == KeyCode.None ? 8 : 55), rect.center.y);
                        window.SendEvent(new Event { type = EventType.MouseDown, button = 0, clickCount = 1, mousePosition = point });
                        window.SendEvent(new Event { type = EventType.MouseUp, button = 0, clickCount = 1, mousePosition = point });
                        if (key != KeyCode.None) {
                            for (var frame = 0; frame < 4; frame++) { window.Repaint(); yield return null; }
                            Assert.That(focused, Does.StartWith("RiseOn.SerObjectField."), "The real ObjectField must own keyboard focus.");
                            window.SendEvent(new Event { type = EventType.KeyDown, keyCode = key });
                        }
                        var deadline = EditorApplication.timeSinceStartup + 5;
                        while (!Resources.FindObjectsOfTypeAll<ObjectSearchWindow>().Any() && EditorApplication.timeSinceStartup < deadline) yield return null;
                        var pickers = Resources.FindObjectsOfTypeAll<ObjectSearchWindow>();
                        Assert.That(pickers.Length, Is.EqualTo(1), $"Layout and input must identify the same field: width={width}, property={name}, key={key}.");
                        foreach (var picker in pickers) {
                            using var escape = UnityEngine.UIElements.KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Escape });
                            picker.rootVisualElement.SendEvent(escape);
                        }
                        deadline = EditorApplication.timeSinceStartup + 5;
                        while (Resources.FindObjectsOfTypeAll<ObjectSearchWindow>().Any() && EditorApplication.timeSinceStartup < deadline) yield return null;
                        Assert.That(Resources.FindObjectsOfTypeAll<ObjectSearchWindow>(), Is.Empty, "Escape must close the pack picker within five seconds.");
                        Assert.That(EditorJsonUtility.ToJson(host), Is.EqualTo(bytes));
                        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
                        Assert.That(marker.name, Is.EqualTo("Before picker"), "Cancel must leave the preceding Undo operation reachable.");
                        Assert.That(EditorJsonUtility.ToJson(host), Is.EqualTo(bytes));
                        window.Focus();
                    }
                }
            } finally {
                window.Draw = null;
                foreach (var popup in Resources.FindObjectsOfTypeAll<EditorWindow>().Except(before)) if (popup && popup != window) popup.Close();
                window.Close(); Object.DestroyImmediate(host); Object.DestroyImmediate(marker);
            }
        }
    }
    internal sealed class SerObjectActivationHost : ScriptableObject {
        public SerObject<GameObject> first;
        public SerObject<GameObject> second;
    }
}