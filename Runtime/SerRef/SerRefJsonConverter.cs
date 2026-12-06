#if SERIALIZABLES_SUPPORT_NEWTONSOFT
using System;
using Newtonsoft.Json;

namespace RiseOn.Serializables {
    /// <summary>
    /// Register with the serializer to read and write a reference as its wrapped value.
    /// </summary>
    public sealed class SerRefJsonConverter<TValue> : JsonConverter<SerRef<TValue>> where TValue : class {
        public override void WriteJson(JsonWriter writer, SerRef<TValue> reference, JsonSerializer serializer) {
            serializer.Serialize(writer, reference.Value, typeof(TValue));
        }

        public override SerRef<TValue> ReadJson(JsonReader reader, Type objectType, SerRef<TValue> existingValue, bool hasExistingValue, JsonSerializer serializer) {
            return new SerRef<TValue>(serializer.Deserialize<TValue>(reader));
        }
    }
}
#endif