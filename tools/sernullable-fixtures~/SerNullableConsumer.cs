using System.Collections.Generic;
using RiseOn.Serializables;
using UnityEngine;

public class SerNullableConsumer : MonoBehaviour {
    [SerializeField, InheritedValue(nameof(InheritedGain), "Shared audio defaults")]
    private SerNullable<float> gain;
    [SerializeField] private SerNullable<List<int>> limits;
    [SerializeField] private SerNullable<string> label;

    private float InheritedGain => 0.75f;
    public float Gain => gain.GetValueOrDefault(InheritedGain);
    public float? NullableGain => gain.ToNullable();
    public void SetGain(float? value) { gain = SerNullable.FromNullable(value); }
}