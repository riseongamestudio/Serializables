// Only copied into disposable batchmode projects by the acceptance tools.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class TransientPickerFixture {
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type Container;
    private static readonly Type Host;
    private static readonly PropertyInfo HostWindow;
    private static readonly PropertyInfo Root;
    private static readonly PropertyInfo WindowId;
    private static readonly PropertyInfo ActualView;
    private static readonly string TransientId;
    private static readonly HashSet<int> Existing = new HashSet<int>();

    static TransientPickerFixture() {
        if (!Application.isBatchMode) return;
        try {
            var editor = typeof(EditorWindow).Assembly;
            Container = editor.GetType("UnityEditor.ContainerWindow", true);
            var host = Host = editor.GetType("UnityEditor.HostView", true);
            HostWindow = host.GetProperty("window", Instance);
            Root = Container.GetProperty("rootView", Instance);
            WindowId = Container.GetProperty("windowID", Instance);
            ActualView = host.GetProperty("actualView", Instance);
            TransientId = (string)Container.GetField("s_ContextMenuID", Static).GetValue(null);
            if (HostWindow == null || Root == null || WindowId == null || ActualView == null || string.IsNullOrEmpty(TransientId))
                throw new MissingMemberException("Transient picker bindings are unavailable.");
            foreach (var item in Resources.FindObjectsOfTypeAll(Container)) Existing.Add(item.GetInstanceID());
            var changed = host.GetEvent("actualViewChanged", Static);
            var callback = Delegate.CreateDelegate(changed.EventHandlerType,
                typeof(TransientPickerFixture).GetMethod(nameof(BeforeShow), Static));
            changed.GetAddMethod(true).Invoke(null, new object[] { callback });
            Debug.Log("TRANSIENT_PICKER_FIXTURE_READY");
        } catch (Exception error) {
            Debug.LogException(error);
            EditorApplication.delayCall += () => EditorApplication.Exit(1);
        }
    }

    private static void BeforeShow(object host) {
        var view = ActualView.GetValue(host) as EditorWindow;
        if (view == null) return;
        var name = view.GetType().FullName;
        if (name != "RiseOn.Utils.Editor.SearchWindow.ChoiceSearchWindow" &&
            name != "RiseOn.Utils.Editor.SearchWindow.SearchListWindow") return;
        // EditorWindow creates its empty container before assigning HostView.actualView,
        // then assigns rootView and calls native Show. Prevent persistence before that call.
        var candidates = new List<UnityEngine.Object>();
        foreach (var item in Resources.FindObjectsOfTypeAll(Container))
            if (!Existing.Contains(item.GetInstanceID()) && Root.GetValue(item) == null) candidates.Add(item);
        if (candidates.Count == 0) return; // Nested CreateGUI already armed this owner.
        var pending = 0;
        foreach (var item in Resources.FindObjectsOfTypeAll(Host)) {
            if (HostWindow.GetValue(item) != null) continue;
            var pendingView = ActualView.GetValue(item) as EditorWindow;
            if (pendingView == null) continue;
            var pendingName = pendingView.GetType().FullName;
            if (pendingName != "RiseOn.Utils.Editor.SearchWindow.ChoiceSearchWindow" &&
                pendingName != "RiseOn.Utils.Editor.SearchWindow.SearchListWindow")
                throw new InvalidOperationException("Unrelated unparented editor window.");
            pending++;
        }
        if (candidates.Count > 2 || candidates.Count != pending)
            throw new InvalidOperationException("Picker host/container mismatch: " + pending + "/" + candidates.Count);
        // ChoiceSearchWindow.CreateGUI can open SearchListWindow synchronously while
        // the owner still has no rootView. Both containers must be transient now.
        foreach (var container in candidates) {
        // Unity's own context-menu identity skips LoadGeometry/SaveGeometry. This changes
        // this transient instance only; it does not change EditorPrefs or static engine state.
        WindowId.SetValue(container, TransientId);
        Existing.Add(container.GetInstanceID());
        if (!Equals(WindowId.GetValue(container), TransientId)) throw new InvalidOperationException("Transient identity rejected.");
        Debug.Log("TRANSIENT_PICKER_FIXTURE_ARMED " + name);
        }
    }
}