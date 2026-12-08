using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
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
    private object parent;
    private ScriptableObject container;
    private UnityEditor.Editor inspector;
    private static readonly BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private readonly List<string> geometry = new();

    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool GetUserObjectInformation(IntPtr handle, int index, StringBuilder name, uint size, out uint needed);

    private static string DesktopName(IntPtr handle) {
        var name = new StringBuilder(256);
        if (!GetUserObjectInformation(handle, 2, name, 512, out _)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return name.ToString();
    }
    private static void RequireDesktop() {
        var expected = Environment.GetEnvironmentVariable("RISEON_UNITY_DESKTOP");
        var actual = DesktopName(GetThreadDesktop(GetCurrentThreadId()));
        if (string.IsNullOrEmpty(expected) || !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Capture requires the runner's actual isolated Windows desktop.");
        var input = OpenInputDesktop(0, false, 1);
        if (input == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try {
            if (string.Equals(actual, DesktopName(input), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Capture cannot use the input desktop.");
        } finally { CloseDesktop(input); }
    }

    public static void Run() {
        RequireDesktop();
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
            Capture(width, true, "nested", 110, false, false);
            Capture(width, false, "nested", 110, false, false);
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
    }
    private static void CapturePlay(PlayModeStateChange state) {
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

    private static void Capture(int width, bool active, string page, float labelWidth, bool mixed, bool locked, bool gestures = false) {
        Directory.CreateDirectory(Shots);
        var imageFolder = gestures ? Path.Combine(Output, "gesture-shots") : Shots;
        Directory.CreateDirectory(imageFolder);
        var first = CreateInstance<NullableFixture>();
        first.name = "SerNullable Inspector fixture";
        first.inheritedObject = first;
        first.ordinaryObject = first;
        foreach (var field in typeof(NullableFixture).GetFields()) {
            if (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(SerNullable<>)) {
                var provider = field.GetCustomAttribute<InheritedValueAttribute>();
                if (active) {
                    var value = provider == null ? Activator.CreateInstance(field.FieldType.GetGenericArguments()[0]) : typeof(NullableFixture).GetField(provider.Value).GetValue(first);
                    field.SetValue(first, Activator.CreateInstance(field.FieldType, new[] { value }));
                }
            }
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
        RequireDesktop();
        // Native IMGUI needs a window host; the process runs on an isolated desktop.
        var assembly = typeof(EditorWindow).Assembly;
        var hostType = assembly.GetType("UnityEditor.HostView");
        var containerType = assembly.GetType("UnityEditor.ContainerWindow");
        window.parent = CreateInstance(hostType);
        hostType.GetProperty("actualView", flags).SetValue(window.parent, window);
        typeof(EditorWindow).GetField("m_Parent", flags).SetValue(window, window.parent);
        window.container = CreateInstance(containerType);
        // A capture is transient: skip Unity's native geometry Load/Save before Show.
        var transientId = (string)containerType.GetField("s_ContextMenuID", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        if (string.IsNullOrEmpty(transientId)) throw new InvalidOperationException("Transient capture identity is unavailable.");
        containerType.GetProperty("windowID", flags).SetValue(window.container, transientId);
        containerType.GetProperty("position", flags).SetValue(window.container, window.position);
        containerType.GetProperty("rootView", flags).SetValue(window.container, window.parent);
        typeof(EditorWindow).GetMethod("MakeParentsSettingsMatchMe", flags).Invoke(window, null);
        var mode = Enum.Parse(assembly.GetType("UnityEditor.ShowMode"), "Utility");
        containerType.GetMethod("Show", flags).Invoke(window.container, new[] { mode, (object)false, false, false });
        window.position = new Rect(-20000, -20000, width, Height);
        var scale = EditorGUIUtility.pixelsPerPoint;
        window.target = new RenderTexture(Mathf.RoundToInt(width * scale), Mathf.RoundToInt(Height * scale), 0);
        window.target.Create();
        for (var i = 0; i < 5; i++) {
            window.SendEvent(new Event { type = EventType.Layout });
            typeof(EditorWindow).Assembly.GetType("UnityEditor.GUIView").GetMethod("RepaintImmediately").Invoke(window.parent, null);
            foreach (var item in window.trees) ExpandPreviews(item);
            if (window.inspector != null) ExpandPreviews(((OdinEditor)window.inspector).Tree);
            System.Threading.Thread.Sleep(60);
        }
        if (page is "nulls") {
            if (first.options.Value != null || first.list.Value != null || first.text.Value != null) throw new Exception("Drawing must retain explicit nulls.");
        }
        if (gestures && page is "nulls") {
            var results = new List<string>();
            foreach (var fieldName in new[] { "options", "list" }) {
                var property = window.trees[0].GetPropertyAtPath(fieldName);
                var rect = property.LastDrawnValueRect;
                Click(window, new Vector2(rect.xMax - 25, rect.y + 9));
                Check(fieldName is "options" ? first.options.Value != null : first.list.Value != null, "Create click replaces null " + fieldName, results);
                if (mixed) Check(fieldName is "options" ? second.options.Value.gain == 0.65f : second.list.Value.Count == 1 && second.list.Value[0] == 42, "Mixed Create retains existing " + fieldName, results);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Check(fieldName is "options" ? first.options.Value == null : first.list.Value == null, "One Undo restores null " + fieldName, results);
                Undo.PerformRedo();
                Check(fieldName is "options" ? first.options.Value != null : first.list.Value != null, "Redo restores created " + fieldName, results);
                window.SendEvent(new Event { type = EventType.Layout });
                typeof(EditorWindow).Assembly.GetType("UnityEditor.GUIView").GetMethod("RepaintImmediately").Invoke(window.parent, null);
            }
            File.WriteAllLines(Path.Combine(Output, mixed ? "gestures-nulls-mixed.txt" : "gestures-nulls.txt"), results);
        }
        if (gestures && page is "scalars" && !mixed) {
            var results = new List<string>();
            var rect = window.trees[0].GetPropertyAtPath("gain").LastDrawnValueRect;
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
            var rect = window.trees[0].GetPropertyAtPath("gain").LastDrawnValueRect;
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
            var property = window.trees[0].GetPropertyAtPath("options");
            var rect = property.LastDrawnValueRect;
            var point = new Vector2(rect.x + 40, rect.y + 9);
            Click(window, point);
            Check(!property.Children[nameof(SerNullable<NullableOptions>.value)].State.Expanded && !first.options.HasValue, "Disabled inherited foldout closes without changing data", results);
            Click(window, point);
            Check(property.Children[nameof(SerNullable<NullableOptions>.value)].State.Expanded && !first.options.HasValue, "Disabled inherited foldout reopens", results);
            var before = EditorJsonUtility.ToJson(first);
            var drawer = Array.Find(property.GetActiveDrawerChain().BakedDrawerArray, item => item.GetType().Name.StartsWith("SerNullableDrawer"));
            var preview = (PropertyTree)drawer.GetType().GetField("previewTree", flags).GetValue(drawer);
            Click(window, point, true);
            Check(!preview.GetRootProperty(0).State.Expanded && !preview.GetRootProperty(0).Children["limit"].State.Expanded, "Alt-click closes preview descendants", results);
            Click(window, point, true);
            Check(preview.GetRootProperty(0).State.Expanded && preview.GetRootProperty(0).Children["limit"].State.Expanded, "Alt-click opens preview descendants", results);
            var nested = preview.GetRootProperty(0).Children["limit"].LastDrawnValueRect;
            Click(window, new Vector2(nested.x + 6, nested.y + 9));
            Check(EditorJsonUtility.ToJson(first) == before && first.inheritedOptions.limit.Value == 12, "Disabled parent blocks nested checkbox and preserves provider", results);
            var header = window.trees[0].GetPropertyAtPath("header");
            Click(window, new Vector2(40, header.LastDrawnValueRect.y + 9));
            Check(!first.header.HasValue, "Header caption does not toggle override", results);
            var headerDrawer = Array.Find(header.GetActiveDrawerChain().BakedDrawerArray, item => item.GetType().Name.StartsWith("SerNullableDrawer"));
            var headerPreview = (PropertyTree)headerDrawer.GetType().GetField("previewTree", flags).GetValue(headerDrawer);
            var field = headerPreview.GetRootProperty(0).LastDrawnValueRect;
            Click(window, new Vector2(field.x - 10.5f, field.y + 9));
            Check(first.header.HasValue && first.header.Value == 0.75f, "Header checkbox is on the field row and seeds correctly", results);
            var lockedRect = window.trees[0].GetPropertyAtPath("locked").LastDrawnValueRect;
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
            typeof(EditorWindow).Assembly.GetType("UnityEditor.GUIView").GetMethod("RepaintImmediately").Invoke(window.parent, null);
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
        window.geometry.Insert(0, "pixelsPerPoint=" + scale + " window=" + window.position + " canvasHeight=" + canvasHeight + " tiled=true wide=" + (window.position.width > 333) + " desktop=" + Environment.GetEnvironmentVariable("RISEON_UNITY_DESKTOP"));
        File.WriteAllLines(Path.Combine(imageFolder, name + ".txt"), window.geometry);
        if (gestures && page is "nulls") {
            var resultPath = Path.Combine(Output, mixed ? "gestures-nulls-mixed.txt" : "gestures-nulls.txt");
            var results = new List<string>(File.ReadAllLines(resultPath));
            foreach (var item in window.trees) {
                var text = item.GetPropertyAtPath("text").Children[nameof(SerNullable<string>.value)];
                text.Info.GetEditableAttributesList().Add(new TextAreaAttribute());
                text.RefreshSetup();
            }
            for (var frame = 0; frame < 3; frame++) {
                window.SendEvent(new Event { type = EventType.Layout });
                typeof(EditorWindow).Assembly.GetType("UnityEditor.GUIView").GetMethod("RepaintImmediately").Invoke(window.parent, null);
            }
            Check(first.text.Value == null, "TextArea repaint retains semantic null", results);
            if (mixed) Check(second.text.Value == "Second target", "TextArea repaint preserves the other selected string", results);
            File.WriteAllLines(resultPath, results);
        }
        RenderTexture.active = null;
        foreach (var item in window.trees) item.Dispose();
        if (window.inspector != null) DestroyImmediate(window.inspector);
        containerType.GetMethod("Close", flags).Invoke(window.container, null);
        if ((ScriptableObject)window.parent != null) DestroyImmediate((ScriptableObject)window.parent);
        DestroyImmediate(window);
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
                var drawer = Array.Find(property.GetActiveDrawerChain().BakedDrawerArray, item => item.GetType().Name.StartsWith("SerNullableDrawer"));
                if (drawer == null) continue;
                var preview = (PropertyTree)drawer.GetType().GetField("previewTree", flags).GetValue(drawer);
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
                var names = page is "nulls" ? new[] { "ordinaryOptions", "options", "ordinaryList", "list", "ordinaryText", "text" } : page is "nested" ? new[] { "ordinaryNested", "nested" } : page is "scalars"
                    ? new[] { "ordinaryGain", "gain", "ordinaryBool", "loop", "ordinaryMode", "mode", "ordinaryText", "text", "ordinaryColor", "color", "ordinaryVector", "vector", "ordinaryObject", "reference", "ordinaryUnknown", "unknown", "ordinaryHidden", "hidden" }
                    : new[] { "ordinaryOptions", "options", "ordinaryHeader", "header", "ordinaryList", "list", "ordinaryElements", "elements", "ordinaryLocked", "locked", "ordinaryUnknownList", "unknownList" };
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