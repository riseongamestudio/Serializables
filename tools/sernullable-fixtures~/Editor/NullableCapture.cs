using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiseOn.Serializables.Editor;
using RiseOn.Serializables;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

public class NullableCapture : EditorWindow {
    internal static string Output => Environment.GetEnvironmentVariable("SERNULLABLE_OUTPUT") ?? throw new InvalidOperationException("Set SERNULLABLE_OUTPUT.");
    private static string Shots => Environment.GetEnvironmentVariable("SERNULLABLE_SHOTS") ?? Path.Combine(Output, "shots");
    private RenderTexture target;
    private PropertyTree tree;
    private PropertyTree[] trees;
    private string page;
    private bool locked;
    private float labelWidth;
    private float contentHeight;
    private float scrollOffset;
    private UnityEditor.Editor inspector;
    private readonly List<string> geometry = new();

    public static void Run() {
        Directory.CreateDirectory(Shots);
        foreach (var width in new[] { 215, 640 }) {
            foreach (var active in new[] { false, true }) {
                foreach (var page in new[] { "scalars", "structure" }) {
                    foreach (var labelWidth in width is 215 ? new[] { 70f, 110f } : new[] { 90f, 160f }) Capture(width, active, page, labelWidth, false, false);
                }
            }
            Capture(width, true, "nulls", 110, false, false);
            Capture(width, true, "nulls", 110, true, false);
            Capture(width, true, "nulls", 110, false, true);
            Capture(width, true, "scalars", 110, true, false);
            Capture(width, true, "structure", 110, false, true);
            Capture(width, true, nameof(NullableFixture.nested), 110, false, false);
            Capture(width, false, nameof(NullableFixture.nested), 110, false, false);
            Capture(width, true, "real", 110, false, false);
            Capture(width, false, "real", 110, false, false);
        }
    }
    public static void All() {
        File.WriteAllText(Path.Combine(Output, "gesture-progress.txt"), string.Empty);
        Run();
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
        EditorApplication.playModeStateChanged += CapturePlay;
        EditorApplication.EnterPlaymode();

        static void CapturePlay(PlayModeStateChange state) {
            if (state is PlayModeStateChange.EnteredPlayMode) {
                Capture(300, true, "scalars", 110, false, false);
                Capture(640, true, "structure", 110, false, false);
                EditorApplication.ExitPlaymode();
            }
            if (state is PlayModeStateChange.EnteredEditMode) {
                EditorApplication.playModeStateChanged -= CapturePlay;
                var failed = false;
                foreach (var page in new[] { "scalars", "structure", "mixed" }) {
                    try {
                        Capture(page is "mixed" ? 640 : 300, page is "mixed", page is "structure" ? "structure" : "scalars", page is "mixed" ? 110 : 90, page is "mixed", false, true);
                    } catch (Exception error) {
                        failed = true;
                        Debug.LogException(error);
                    }
                }
                try {
                    Capture(300, true, "nulls", 110, false, false, true);
                    Capture(640, true, "nulls", 110, true, false, true);
                } catch (Exception error) {
                    failed = true;
                    Debug.LogException(error);
                }
                EditorApplication.Exit(failed ? 1 : 0);
            }
        }
    }


    private static void Capture(int width, bool active, string page, float labelWidth, bool mixed, bool locked, bool gestures = false) {
        Directory.CreateDirectory(Shots);
        var imageFolder = gestures ? Path.Combine(Output, "gesture-shots") : Shots;
        Directory.CreateDirectory(imageFolder);
        var first = CreateInstance<NullableFixture>();
        first.name = "SerNullable Inspector fixture";
        first.inheritedObject = first;
        first.ordinaryObject = first;
        if (active) {
            first.gain = new(first.inheritedGain);
            first.loop = new(first.inheritedBool);
            first.mode = new(first.inheritedMode);
            first.text = new(first.inheritedText);
            first.color = new(first.inheritedColor);
            first.vector = new(first.inheritedVector);
            first.reference = new(first.inheritedObject);
            first.unknown = new(0f);
            first.hidden = new(first.inheritedVector);
            first.options = new(first.inheritedOptions);
            first.header = new(first.inheritedGain);
            first.list = new(first.inheritedList);
            first.locked = new(first.inheritedGain);
            first.nested = new(first.inheritedNested);
            first.unknownList = new(new List<int>());
        }
        if (page is "nulls") {
            first.inheritedOptions = null;
            first.inheritedList = null;
            first.options = new SerNullable<NullableOptions>(null);
            first.list = new SerNullable<List<int>>(null);
            first.text = new SerNullable<string>(null);
        }
        var second = Instantiate(first);
        if (page is "nulls" && mixed) {
            second.options = new SerNullable<NullableOptions>(new NullableOptions());
            second.list = new SerNullable<List<int>>(new List<int> { 42 });
        }
        if (mixed) {
            second.gain = default;
            second.loop = new SerNullable<bool>(false);
            second.mode = new SerNullable<NullableMode>(NullableMode.Replace);
            second.text = new SerNullable<string>("Second target");
            second.vector = new SerNullable<Vector3>(Vector3.one);
        }
        var window = CreateInstance<NullableCapture>();
        window.page = page;
        window.locked = locked;
        window.labelWidth = labelWidth;
        window.tree = mixed ? PropertyTree.Create(first, second) : PropertyTree.Create(first);
        if (page is "real") {
            window.inspector = UnityEditor.Editor.CreateEditor(first, typeof(OdinEditor));
            Debug.Log("REAL_EDITOR " + window.inspector.GetType());
        }
        window.trees = new[] { window.tree, mixed ? PropertyTree.Create(first, second) : PropertyTree.Create(first), mixed ? PropertyTree.Create(first, second) : PropertyTree.Create(first) };
        foreach (var item in window.trees) { item.UpdateTree(); Expand(item.RootProperty); }
        window.contentHeight = page is "scalars" ? 1600 : 2700;
        const int Height = 800;
        window.minSize = new Vector2(width, Height);
        window.maxSize = new Vector2(width, Height);
        window.position = new Rect(-20000, -20000, width, Height);
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SERNULLABLE_DESKTOP"))) throw new InvalidOperationException("Capture requires the runner's isolated Windows desktop.");
        // Native IMGUI needs a window host; the process runs on an isolated desktop.
        window.ShowUtility();
        window.position = new Rect(40, 40, width, Height);
        var scale = EditorGUIUtility.pixelsPerPoint;
        window.target = new RenderTexture(Mathf.RoundToInt(width * scale), Mathf.RoundToInt(Height * scale), 0);
        window.target.Create();
        for (var i = 0; i < 5; i++) {
            window.SendEvent(new Event { type = EventType.Layout });
            window.SendEvent(new Event { type = EventType.Repaint });
            foreach (var item in window.trees) ExpandPreviews(item);
            if (window.inspector != null) ExpandPreviews(((OdinEditor)window.inspector).Tree);
            System.Threading.Thread.Sleep(60);
        }
        if (page is "nulls") {
            if (first.options.Value != null || first.list.Value != null || first.text.Value != null) throw new Exception("Drawing must retain explicit nulls.");
        }
        if (gestures && page is "nulls") {
            var results = new List<string>();
            foreach (var fieldName in new[] { nameof(NullableFixture.options), nameof(NullableFixture.list) }) {
                var property = window.trees[0].GetPropertyAtPath(fieldName);
                var rect = property.LastDrawnValueRect;
                Click(window, new Vector2(rect.xMax - 25, rect.y + 9));
                Check(fieldName is nameof(NullableFixture.options) ? first.options.Value != null : first.list.Value != null, "Create click replaces null " + fieldName, results);
                if (mixed) Check(fieldName is nameof(NullableFixture.options) ? second.options.Value.gain == 0.65f : second.list.Value.Count == 1 && second.list.Value[0] == 42, "Mixed Create retains existing " + fieldName, results);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Check(fieldName is nameof(NullableFixture.options) ? first.options.Value == null : first.list.Value == null, "One Undo restores null " + fieldName, results);
                Undo.PerformRedo();
                Check(fieldName is nameof(NullableFixture.options) ? first.options.Value != null : first.list.Value != null, "Redo restores created " + fieldName, results);
                window.SendEvent(new Event { type = EventType.Layout });
                window.SendEvent(new Event { type = EventType.Repaint });
            }
            File.WriteAllLines(Path.Combine(Output, mixed ? "gestures-nulls-mixed.txt" : "gestures-nulls.txt"), results);
        }
        if (gestures && page is "scalars" && !mixed) {
            var results = new List<string>();
            var rect = window.trees[0].GetPropertyAtPath(nameof(NullableFixture.gain)).LastDrawnValueRect;
            var point = new Vector2(rect.x - 9, rect.y + 9);
            Click(window, point);
            Check(first.gain.HasValue && first.gain.Value == 0.75f, "Checkbox click seeds inherited gain", results);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(!first.gain.HasValue, "One Undo restores empty", results);
            Undo.PerformRedo();
            Check(first.gain.HasValue && first.gain.Value == 0.75f, "Redo restores seed and flag", results);
            window.SendEvent(new Event { type = EventType.Layout });
            Click(window, point);
            Check(!first.gain.HasValue, "Second click disables", results);
            first.inheritedGain = 0.9f;
            Click(window, point);
            Check(first.gain.HasValue && first.gain.Value == 0.75f, "Reenable restores retained value", results);
            window.locked = true;
            Click(window, point);
            Check(first.gain.HasValue, "Read-only scope rejects checkbox click", results);
            window.locked = false;
            File.WriteAllLines(Path.Combine(Output, "gestures-scalars.txt"), results);
        }
        if (gestures && mixed && page is "scalars") {
            var results = new List<string>();
            var rect = window.trees[0].GetPropertyAtPath(nameof(NullableFixture.gain)).LastDrawnValueRect;
            Click(window, new Vector2(rect.x - 9, rect.y + 9));
            Check(first.gain.HasValue && second.gain.HasValue && first.gain.Value == 0.75f && second.gain.Value == 0.75f, "Mixed checkbox enables each target with its effective value", results);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(first.gain.HasValue && !second.gain.HasValue, "One mixed Undo restores both original states", results);
            Undo.PerformRedo();
            Check(first.gain.HasValue && second.gain.HasValue, "Mixed Redo restores both overrides", results);
            File.WriteAllLines(Path.Combine(Output, "gestures-mixed.txt"), results);
        }
        if (gestures && page is "structure") {
            var results = new List<string>();
            var property = window.trees[0].GetPropertyAtPath(nameof(NullableFixture.options));
            var rect = property.LastDrawnValueRect;
            var point = new Vector2(rect.x + 40, rect.y + 9);
            Click(window, point);
            Check(!property.Children[nameof(SerNullable<NullableOptions>.value)].State.Expanded && !first.options.HasValue, "Disabled inherited foldout closes without changing data", results);
            Click(window, point);
            Check(property.Children[nameof(SerNullable<NullableOptions>.value)].State.Expanded && !first.options.HasValue, "Disabled inherited foldout reopens", results);
            var before = EditorJsonUtility.ToJson(first);
            var preview = property.GetActiveDrawerChain().BakedDrawerArray.OfType<ISerNullablePreview>().Single().PreviewTree;
            Click(window, point, true);
            Check(!preview.GetRootProperty(0).State.Expanded && !preview.GetRootProperty(0).Children[nameof(NullableOptions.limit)].State.Expanded, "Alt-click closes preview descendants", results);
            Click(window, point, true);
            Check(preview.GetRootProperty(0).State.Expanded && preview.GetRootProperty(0).Children[nameof(NullableOptions.limit)].State.Expanded, "Alt-click opens preview descendants", results);
            var nested = preview.GetRootProperty(0).Children[nameof(NullableOptions.limit)].LastDrawnValueRect;
            Click(window, new Vector2(nested.x + 6, nested.y + 9));
            Check(EditorJsonUtility.ToJson(first) == before && first.inheritedOptions.limit.Value == 12, "Disabled parent blocks nested checkbox and preserves provider", results);
            var header = window.trees[0].GetPropertyAtPath(nameof(NullableFixture.header));
            Click(window, new Vector2(40, header.LastDrawnValueRect.y + 9));
            Check(!first.header.HasValue, "Header caption does not toggle override", results);
            var headerPreview = header.GetActiveDrawerChain().BakedDrawerArray.OfType<ISerNullablePreview>().Single().PreviewTree;
            var field = headerPreview.GetRootProperty(0).LastDrawnValueRect;
            Click(window, new Vector2(field.x - 10.5f, field.y + 9));
            Check(first.header.HasValue && first.header.Value == 0.75f, "Header checkbox is on the field row and seeds correctly", results);
            var lockedRect = window.trees[0].GetPropertyAtPath(nameof(NullableFixture.locked)).LastDrawnValueRect;
            Click(window, new Vector2(lockedRect.x - 9, lockedRect.y + 9));
            Check(!first.locked.HasValue, "ReadOnly attribute blocks checkbox click", results);
            File.WriteAllLines(Path.Combine(Output, "gestures-structure.txt"), results);
        }
        var canvasHeight = Mathf.RoundToInt(window.contentHeight * scale);
        var image = new Texture2D(window.target.width, canvasHeight, TextureFormat.RGB24, false);
        var layout = new List<string>(window.geometry);
        var tiles = new List<string>();
        for (var top = 0; top < canvasHeight; top += window.target.height) {
            // Keep the native viewport below the desktop limit; stitch unchanged RenderTexture pixels.
            window.scrollOffset = top / scale;
            window.SendEvent(new Event { type = EventType.Layout });
            window.SendEvent(new Event { type = EventType.Repaint });
            var count = Mathf.Min(window.target.height, canvasHeight - top);
            RenderTexture.active = window.target;
            image.ReadPixels(new Rect(0, window.target.height - count, window.target.width, count), 0, canvasHeight - top - count);
            RenderTexture.active = null;
            tiles.Add("tile topPixel=" + top + " heightPixels=" + count + " offsetPoints=" + window.scrollOffset);
        }
        image.Apply();
        window.geometry.Clear();
        window.geometry.AddRange(layout);
        window.geometry.AddRange(tiles);
        var name = page + "-" + width + "-label" + labelWidth + "-" + (Application.isPlaying ? "play" : mixed ? "mixed" : locked ? "readonly" : active ? "on" : "off");
        File.WriteAllBytes(Path.Combine(imageFolder, name + ".png"), image.EncodeToPNG());
        window.geometry.Insert(0, "pixelsPerPoint=" + scale + " window=" + window.position + " canvasHeight=" + canvasHeight + " tiled=true wide=" + (window.position.width > 333) + " desktop=" + Environment.GetEnvironmentVariable("SERNULLABLE_DESKTOP"));
        File.WriteAllLines(Path.Combine(imageFolder, name + ".txt"), window.geometry);
        if (gestures && page is "nulls") {
            var resultPath = Path.Combine(Output, mixed ? "gestures-nulls-mixed.txt" : "gestures-nulls.txt");
            var results = new List<string>(File.ReadAllLines(resultPath));
            foreach (var item in window.trees) {
                var text = item.GetPropertyAtPath(nameof(NullableFixture.text)).Children[nameof(SerNullable<string>.value)];
                text.Info.GetEditableAttributesList().Add(new TextAreaAttribute());
                text.RefreshSetup();
            }
            for (var frame = 0; frame < 3; frame++) {
                window.SendEvent(new Event { type = EventType.Layout });
                window.SendEvent(new Event { type = EventType.Repaint });
            }
            Check(first.text.Value == null, "TextArea repaint retains semantic null", results);
            if (mixed) Check(second.text.Value == "Second target", "TextArea repaint preserves the other selected string", results);
            File.WriteAllLines(resultPath, results);
        }
        RenderTexture.active = null;
        foreach (var item in window.trees) item.Dispose();
        if (window.inspector != null) DestroyImmediate(window.inspector);
        window.Close();
        DestroyImmediate(window.target);
        DestroyImmediate(image);
        DestroyImmediate(first);
        DestroyImmediate(second);

        static void Expand(InspectorProperty property) {
            property.State.Expanded = true;
            foreach (var child in property.Children) Expand(child);
        }
        static void ExpandPreviews(PropertyTree tree) {
            foreach (var property in tree.EnumerateTree()) {
                property.State.Expanded = true;
                var type = property.ValueEntry?.TypeOfValue;
                if (type == null || !type.IsGenericType || type.GetGenericTypeDefinition() != typeof(SerNullable<>)) continue;
                var preview = property.GetActiveDrawerChain().BakedDrawerArray.OfType<ISerNullablePreview>().SingleOrDefault()?.PreviewTree;
                if (preview is null) continue;
                ExpandPreviews(preview);
            }
        }
        static void Click(NullableCapture window, Vector2 point, bool alt = false) {
            window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = point, alt = alt });
            window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = point, alt = alt });
        }
        static void Check(bool condition, string message, List<string> results) {
            File.AppendAllText(Path.Combine(Output, "gesture-progress.txt"), (condition ? "PASS " : "FAIL ") + message + "\n");
            if (!condition) throw new Exception(message);
            results.Add("PASS " + message);
        }
    }

    private void OnGUI() {
        if (target == null || tree == null) return;
        if (Event.current.type is EventType.Repaint) {
            RenderTexture.active = target;
            GL.Clear(true, true, new Color(0.22f, 0.22f, 0.22f));
            GL.LoadPixelMatrix(0, target.width, target.height, 0);
            geometry.Clear();
        }
        EditorGUIUtility.labelWidth = labelWidth;
        EditorGUIUtility.fieldWidth = 10;
        EditorGUIUtility.wideMode = position.width > 333;
        EditorGUIUtility.hierarchyMode = true;
        if (inspector != null) {
            GUILayout.BeginArea(new Rect(0, -scrollOffset, position.width, contentHeight));
            GUILayout.BeginVertical(EditorStyles.inspectorDefaultMargins);
            GUIHelper.PushContextWidth(position.width);
            inspector.OnInspectorGUI();
            GUIHelper.PopContextWidth();
            if (Event.current.type is EventType.Repaint) {
                foreach (var item in ((OdinEditor)inspector).Tree.RootProperty.Children) geometry.Add(item.Path + " " + item.LastDrawnValueRect);
            }
            GUILayout.EndVertical();
            GUILayout.EndArea();
            return;
        }
        GUILayout.BeginArea(new Rect(0, -scrollOffset, position.width, contentHeight));
        GUILayout.BeginHorizontal();
        GUILayout.Space(15);
        GUIHelper.PushContextWidth(position.width - 24);
        GUILayout.BeginVertical(GUILayout.Width(position.width - 24), GUILayout.MinWidth(0), GUILayout.MaxWidth(position.width - 24));
        GUILayout.Space(8);
        GUILayout.Label(page + " | " + Mathf.RoundToInt(position.width) + " | L" + labelWidth + (locked ? " | Locked" : ""), EditorStyles.boldLabel, GUILayout.MinWidth(0));
        using (new EditorGUI.DisabledScope(locked)) {
            for (var indent = 0; indent < 3; indent++) {
                tree = trees[indent];
                tree.BeginDraw(true);
                EditorGUI.indentLevel = 0;
                GUILayout.Space(8);
                GUILayout.Label("Indent " + indent, EditorStyles.boldLabel);
                EditorGUI.indentLevel = indent;
                var names = page is "nulls" ? new[] { nameof(NullableFixture.ordinaryOptions), nameof(NullableFixture.options), nameof(NullableFixture.ordinaryList), nameof(NullableFixture.list), nameof(NullableFixture.ordinaryText), nameof(NullableFixture.text) } : page is nameof(NullableFixture.nested) ? new[] { nameof(NullableFixture.ordinaryNested), nameof(NullableFixture.nested) } : page is "scalars"
                    ? new[] { nameof(NullableFixture.ordinaryGain), nameof(NullableFixture.gain), nameof(NullableFixture.ordinaryBool), nameof(NullableFixture.loop), nameof(NullableFixture.ordinaryMode), nameof(NullableFixture.mode), nameof(NullableFixture.ordinaryText), nameof(NullableFixture.text), nameof(NullableFixture.ordinaryColor), nameof(NullableFixture.color), nameof(NullableFixture.ordinaryVector), nameof(NullableFixture.vector), nameof(NullableFixture.ordinaryObject), nameof(NullableFixture.reference), nameof(NullableFixture.ordinaryUnknown), nameof(NullableFixture.unknown), nameof(NullableFixture.ordinaryHidden), nameof(NullableFixture.hidden) }
                    : new[] { nameof(NullableFixture.ordinaryOptions), nameof(NullableFixture.options), nameof(NullableFixture.ordinaryHeader), nameof(NullableFixture.header), nameof(NullableFixture.ordinaryList), nameof(NullableFixture.list), nameof(NullableFixture.ordinaryElements), nameof(NullableFixture.elements), nameof(NullableFixture.ordinaryLocked), nameof(NullableFixture.locked), nameof(NullableFixture.ordinaryUnknownList), nameof(NullableFixture.unknownList) };
                foreach (var name in names) {
                    var property = tree.GetPropertyAtPath(name);
                    property.Draw();
                    if (Event.current.type is EventType.Repaint) geometry.Add(indent + " " + name + " " + property.LastDrawnValueRect);
                }
                tree.EndDraw();
            }
        }
        EditorGUI.indentLevel = 0;
        GUILayout.EndVertical();
        GUIHelper.PopContextWidth();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}