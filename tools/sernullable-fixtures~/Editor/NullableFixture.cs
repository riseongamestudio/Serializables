using System;
using System.Collections.Generic;
using RiseOn.Serializables;
using Sirenix.OdinInspector;
using UnityEngine;

public enum NullableMode { Reject, Queue, Replace }
[Serializable] public class NullableOptions {
    public float gain = 0.65f;
    public Vector2 range = new(2, 8);
    public SerNullable<int> limit = new(12);
}
[Serializable] public class NullableNested {
    [LabelText("Settings")] public NullableOptions ordinary = new();
    [LabelText("Settings")] public SerNullable<NullableOptions> optional = new(new NullableOptions());
}
public class NullableFixture : ScriptableObject {
    [HideInInspector] public float inheritedGain = 0.75f;
    [HideInInspector] public bool inheritedBool = true;
    [HideInInspector] public NullableMode inheritedMode = NullableMode.Queue;
    [HideInInspector] public string inheritedText = "Shared audio";
    [HideInInspector] public Color inheritedColor = new(0.3f, 0.6f, 0.9f);
    [HideInInspector] public Vector3 inheritedVector = new(2, 3, 4);
    [HideInInspector] public UnityEngine.Object inheritedObject;
    [HideInInspector] public NullableOptions inheritedOptions = new();
    [HideInInspector] public List<int> inheritedList = new() { 2, 4, 8 };
    [HideInInspector] public string origin = "Shared audio defaults";
    [HideInInspector] public NullableNested inheritedNested = new();
    [LabelText("Gain")] public float ordinaryGain = 0.75f;
    [LabelText("Gain"), InheritedValue(nameof(inheritedGain), "$origin")] public SerNullable<float> gain;
    [LabelText("Loop")] public bool ordinaryBool = true;
    [LabelText("Loop"), InheritedValue(nameof(inheritedBool), "$origin")] public SerNullable<bool> loop;
    [LabelText("Overflow")] public NullableMode ordinaryMode = NullableMode.Queue;
    [LabelText("Overflow"), InheritedValue(nameof(inheritedMode), "$origin")] public SerNullable<NullableMode> mode;
    [LabelText("Name")] public string ordinaryText = "Shared audio";
    [LabelText("Name"), InheritedValue(nameof(inheritedText), "$origin")] public SerNullable<string> text;
    [LabelText("Color")] public Color ordinaryColor = new(0.3f, 0.6f, 0.9f);
    [LabelText("Color"), InheritedValue(nameof(inheritedColor), "$origin")] public SerNullable<Color> color;
    [LabelText("Vector")] public Vector3 ordinaryVector = new(2, 3, 4);
    [LabelText("Vector"), InheritedValue(nameof(inheritedVector), "$origin")] public SerNullable<Vector3> vector;
    [LabelText("Object")] public UnityEngine.Object ordinaryObject;
    [LabelText("Object"), InheritedValue(nameof(inheritedObject), "$origin")] public SerNullable<UnityEngine.Object> reference;
    [LabelText("Unknown")] public float ordinaryUnknown;
    [LabelText("Unknown")] public SerNullable<float> unknown;
    [HideLabel] public Vector3 ordinaryHidden = new(2, 3, 4);
    [HideLabel, InheritedValue(nameof(inheritedVector), "$origin")] public SerNullable<Vector3> hidden;
    [LabelText("Settings")] public NullableOptions ordinaryOptions = new();
    [LabelText("Settings"), InheritedValue(nameof(inheritedOptions), "$origin")] public SerNullable<NullableOptions> options;
    [Header("Ordinary header"), Space(8), LabelText("Gain")] public float ordinaryHeader = 0.75f;
    [Header("Optional header"), Space(8), LabelText("Gain"), InheritedValue(nameof(inheritedGain), "$origin")] public SerNullable<float> header;
    [LabelText("Numbers")] public List<int> ordinaryList = new() { 2, 4, 8 };
    [LabelText("Numbers"), InheritedValue(nameof(inheritedList), "$origin")] public SerNullable<List<int>> list;
    [LabelText("Elements")] public List<float> ordinaryElements = new() { 0.2f, 0.8f };
    [LabelText("Elements")] public List<SerNullable<float>> elements = new() { new(0.2f), default };
    [ReadOnly, LabelText("Locked")] public float ordinaryLocked = 0.75f;
    [ReadOnly, LabelText("Locked"), InheritedValue(nameof(inheritedGain), "$origin")] public SerNullable<float> locked;
    [LabelText("Nested")] public NullableNested ordinaryNested = new();
    [LabelText("Nested"), InheritedValue(nameof(inheritedNested), "$origin")] public SerNullable<NullableNested> nested;
    [LabelText("Unknown list")] public List<int> ordinaryUnknownList = new();
    [LabelText("Unknown list")] public SerNullable<List<int>> unknownList;
}