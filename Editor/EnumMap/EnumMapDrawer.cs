using System;
using System.Collections.Generic;
using System.Reflection;
using RiseOn.Utils;
using RiseOn.Utils.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Serializables.Editor {
    public class EnumMapDrawer<TEnumMap, TKey, TValue> : OdinValueDrawer<TEnumMap>
        where TEnumMap : EnumMap<TKey, TValue>, new()
        where TKey : struct, Enum {
        private readonly SectionRows rows  = new();
        private readonly List<int>    shown = new();

        private string searchText;

        protected override void Initialize() {
            Section.Restore(Property);
        }

        protected override void DrawPropertyLayout(GUIContent label) {
            foreach (var value in ValueEntry.Values) {
                if (value != null) continue;
                CallNextDrawer(label);
                return;
            }

            var needsSync = false;
            foreach (var value in ValueEntry.Values) needsSync |= !value.IsUpToDate;
            if (needsSync && HelpBoxUtils.Draw($"The keys no longer match {typeof(TKey).Name}: it gained, lost or renamed a member since the map was saved.", MessageType.Warning,
                    new GUIContent("Update keys", "Updates each selected map from its own values"))) SyncEnumKey(this);

            var map = ValueEntry.SmartValue;
            // HideLabel lets the owner supply the title and frame.
            if (label == null) {
                DrawRows(this, map);
                return;
            }

            using var section = Section.Foldout(Property, label.text, label.tooltip, padded: false, barValue: true);
            if (Property.State.Expanded) searchText = EditorGUI.TextField(SearchRect(section.BarValue), searchText, EditorStyles.toolbarSearchField);
            if (!section.Open) return;

            DrawRows(this, map);

            static void DrawRows(EnumMapDrawer<TEnumMap, TKey, TValue> context, EnumMap<TKey, TValue> map) {
                var entriesProp = context.Property.Children[nameof(EnumMap<TKey, TValue>.entries)];
                context.rows.Shaded = context.Property.GetAttribute<NoRowShadeAttribute>() == null;
                var entryCount = Math.Min(entriesProp.Children.Count, map.entries.Count);
                var hasSearch  = !string.IsNullOrWhiteSpace(context.searchText);
                context.shown.Clear();
                for (var i = 0; i < entryCount; i++) {
                    if (!hasSearch || KeyLabel(map.entries[i].name).Contains(context.searchText, StringComparison.OrdinalIgnoreCase)) context.shown.Add(i);
                }

                context.rows.Draw(context.shown.Count, i => entriesProp.Children[context.shown[i]].Draw(new GUIContent(KeyLabel(map.entries[context.shown[i]].name))),
                    hasSearch ? $"No keys match '{context.searchText}'" : $"{typeof(TKey).Name} is empty");

                static string KeyLabel(string member) {
                    if (string.IsNullOrEmpty(member)) return string.Empty;
                    var named = typeof(TKey).GetField(member)?.GetCustomAttribute<InspectorNameAttribute>();
                    return named != null ? named.displayName : ObjectNames.NicifyVariableName(member);
                }
            }

            static Rect SearchRect(Rect value) {
                var height = EditorStyles.toolbarSearchField.fixedHeight;
                if (height <= 0 || height >= value.height) return value;
                return InspectorRects.Draw(new Rect(value.x, value.y + (value.height - height) / 2, value.width, height));
            }

            static void SyncEnumKey(EnumMapDrawer<TEnumMap, TKey, TValue> context) {
                context.Property.RecordForUndo("Update keys", true);
                for (var i = 0; i < context.ValueEntry.Values.Count; i++) {
                    var oldMap = context.ValueEntry.Values[i];
                    if (oldMap == null) continue;
                    var newMap = new TEnumMap();
                    foreach (var key in newMap.Keys) newMap[key] = oldMap[key];
                    context.ValueEntry.Values[i] = newMap;
                }

                context.ValueEntry.ApplyChanges();
                context.Property.Tree.UpdateTree();
            }
        }

    }
}