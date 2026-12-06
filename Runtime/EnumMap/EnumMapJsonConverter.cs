#if SERIALIZABLES_SUPPORT_NEWTONSOFT
using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RiseOn.Serializables {
    public partial class EnumMap<TKey, TValue> {
        private const string KeyProperty   = nameof(EnumMapEntry<TKey, TValue>.key);
        private const string NameProperty  = nameof(EnumMapEntry<TKey, TValue>.name);
        private const string ValueProperty = nameof(EnumMapEntry<TKey, TValue>.value);

        internal void WriteJson(JsonWriter writer, JsonSerializer serializer) {
            var keys          = EnumMapKeys<TKey>.keys;
            var names         = EnumMapKeys<TKey>.names;
            var numberType    = Enum.GetUnderlyingType(typeof(TKey));

            writer.WriteStartArray();
            for (int i = 0; i < keys.Length; ++i) {
                writer.WriteStartObject();
                writer.WritePropertyName(KeyProperty);
                writer.WriteValue(Convert.ChangeType(keys[i], numberType, CultureInfo.InvariantCulture));
                writer.WritePropertyName(NameProperty);
                writer.WriteValue(names[i]);
                writer.WritePropertyName(ValueProperty);
                serializer.Serialize(writer, ValueAt(i), typeof(TValue));
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }

        internal void ReadJson(JsonReader reader, JsonSerializer serializer) {
            entries.Clear();

            if (reader.TokenType is JsonToken.StartArray) {
                foreach (var token in JArray.Load(reader)) {
                    if (token is not JObject item) continue;

                    var name = item[NameProperty]?.Type is JTokenType.String ? (string)item[NameProperty] : null;
                    if (!TryReadKey(item[KeyProperty], name, out var key)) continue;

                    entries.Add(new EnumMapEntry<TKey, TValue>(key, name, ReadValue(item[ValueProperty], serializer)));
                }
            } else if (reader.TokenType is JsonToken.StartObject) {
                // {"Name": value}: what Newtonsoft writes for the map when this converter is not compiled.
                foreach (var property in JObject.Load(reader).Properties()) {
                    if (EnumMapKeys<TKey>.nameOrdinals.TryGetValue(property.Name, out var ordinal)) {
                        entries.Add(new EnumMapEntry<TKey, TValue>(EnumMapKeys<TKey>.keys[ordinal], property.Name, ReadValue(property.Value, serializer)));
                    } else if (long.TryParse(property.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) {
                        entries.Add(new EnumMapEntry<TKey, TValue>((TKey)Enum.ToObject(typeof(TKey), number), null, ReadValue(property.Value, serializer)));
                    }
                }
            } else {
                throw new JsonSerializationException($"RiseOn EnumMap: unexpected token {reader.TokenType}, expected an array or an object.");
            }

            entryIndices = null;

            static bool TryReadKey(JToken token, string name, out TKey key) {
                if (token is JValue { Type: JTokenType.Integer } number) {
                    try {
                        key = (TKey)Enum.ToObject(typeof(TKey), number.Value);
                        return true;
                    } catch (ArgumentException) { }
                }

                if (name != null && EnumMapKeys<TKey>.nameOrdinals.TryGetValue(name, out var ordinal)) {
                    key = EnumMapKeys<TKey>.keys[ordinal];
                    return true;
                }

                key = default;
                return false;
            }

            static TValue ReadValue(JToken token, JsonSerializer serializer) {
                return token == null ? default : (TValue)token.ToObject(typeof(TValue), serializer);
            }
        }

    }

    /// <summary>
    /// Register with the serializer to read and write a concrete map as its entries.<br/>
    /// The factory must construct a fresh map of exactly TMap for each non-null JSON value.
    /// </summary>
    public sealed class EnumMapJsonConverter<TMap, TKey, TValue> : JsonConverter
        where TMap : EnumMap<TKey, TValue>
        where TKey : struct, Enum {
        private readonly Func<TMap> create;

        public EnumMapJsonConverter(Func<TMap> create) {
            this.create = create ?? throw new ArgumentNullException(nameof(create));
        }

        public override bool CanConvert(Type objectType) {
            return objectType == typeof(TMap);
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) {
            if (value == null) {
                writer.WriteNull();
                return;
            }

            ((TMap)value).WriteJson(writer, serializer);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer) {
            if (reader.TokenType is JsonToken.Null) return null;

            var map = create();
            if (map == null || map.GetType() != typeof(TMap)) {
                throw new JsonSerializationException($"RiseOn EnumMap: the factory must return a new {typeof(TMap)}.");
            }

            map.ReadJson(reader, serializer);
            return map;
        }
    }
}
#endif