using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace RiseOn.Serializables.JsonTests {
    public class JsonConverterTests {
        public enum Key { Coins = 1, Cash = Coins, Gems = 8 }

        public sealed class Value {
            public string Text;
            public Value(string text) { Text = text; }
        }

        public sealed class Map : EnumMap<Key, int> {
            public readonly string Source;
            public Map(string source) { Source = source; }
        }

        public sealed class OtherMap : EnumMap<Key, int> { }

        private sealed class ValueConverter : JsonConverter<Value> {
            public override void WriteJson(JsonWriter writer, Value value, JsonSerializer serializer) {
                writer.WriteStartObject();
                writer.WritePropertyName(nameof(Value.Text));
                writer.WriteValue(value.Text);
                writer.WriteEndObject();
            }

            public override Value ReadJson(JsonReader reader, Type objectType, Value existingValue, bool hasExistingValue, JsonSerializer serializer) {
                if (reader.TokenType is JsonToken.Null) return null;
                return new Value((string)JObject.Load(reader)[nameof(Value.Text)]);
            }
        }

        private static JsonSerializerSettings Settings() {
            return new JsonSerializerSettings {
                Converters = {
                    new SerRefJsonConverter<Value>(), new ValueConverter(),
                    new EnumMapJsonConverter<Map, Key, int>(() => new Map("factory")),
                    new EnumMapJsonConverter<EnumMap<Key, int>, Key, int>(() => new EnumMap<Key, int>())
                }
            };
        }

        [Test] public void ReferenceRoundTripsTheBareValueThroughItsTypedConverter() {
            var settings = Settings();
            var json = JsonConvert.SerializeObject(new SerRef<Value>(new Value("review")), settings);
            Assert.That(json, Is.EqualTo("{\"Text\":\"review\"}"));
            Assert.That(JsonConvert.DeserializeObject<SerRef<Value>>(json, settings).Value.Text, Is.EqualTo("review"));
        }

        [Test] public void NullReferenceRoundTripsAsJsonNull() {
            var settings = Settings();
            Assert.That(JsonConvert.SerializeObject(default(SerRef<Value>), settings), Is.EqualTo("null"));
            Assert.That(JsonConvert.DeserializeObject<SerRef<Value>>("null", settings).IsNull, Is.True);
        }

        [Test] public void NestedReferencesAndMapsUseTheirOwnClosedConverters() {
            var settings = Settings();
            settings.Converters.Add(new EnumMapJsonConverter<EnumMap<Key, SerRef<Value>>, Key, SerRef<Value>>(() => new EnumMap<Key, SerRef<Value>>()));
            var map = new EnumMap<Key, SerRef<Value>> { [Key.Coins] = new(new Value("nested")) };
            var json = JsonConvert.SerializeObject(map, settings);
            var copy = JsonConvert.DeserializeObject<EnumMap<Key, SerRef<Value>>>(json, settings);
            Assert.That(copy[Key.Coins].Value.Text, Is.EqualTo("nested"));
            Assert.That(copy[Key.Gems].IsNull, Is.True);
        }

        [Test] public void ReferenceReadReplacesAnExistingValue() {
            var converter = new SerRefJsonConverter<Value>();
            using var reader = new JsonTextReader(new StringReader("{\"Text\":\"new\"}"));
            reader.Read();
            var old = new Value("old");
            var value = converter.ReadJson(reader, typeof(SerRef<Value>), new(old), true, JsonSerializer.Create(Settings()));
            Assert.That(value.Value.Text, Is.EqualTo("new"));
            Assert.That(old.Text, Is.EqualTo("old"));
        }

        [Test] public void DerivedMapUsesAFactoryWithoutAParameterlessConstructor() {
            int created = 0;
            var settings = new JsonSerializerSettings { Converters = { new EnumMapJsonConverter<Map, Key, int>(() => { created++; return new Map("typed"); }) } };
            var map = JsonConvert.DeserializeObject<Map>("[{\"key\":99,\"name\":\"Cash\",\"value\":7}]", settings);
            Assert.That(map[Key.Coins], Is.EqualTo(7));
            Assert.That(map[Key.Gems], Is.Zero);
            Assert.That(map.Source, Is.EqualTo("typed"));
            Assert.That(created, Is.EqualTo(1));
        }

        [Test] public void BaseMapRoundTripsCanonicalEntryData() {
            var settings = Settings();
            var map = new EnumMap<Key, int> { [Key.Coins] = 7, [Key.Gems] = 3 };
            var json = JsonConvert.SerializeObject(map, settings);
            var entries = JArray.Parse(json);
            Assert.That(entries.Count, Is.EqualTo(2));
            Assert.That((string)entries[0]["name"], Is.EqualTo("Cash"));
            var copy = JsonConvert.DeserializeObject<EnumMap<Key, int>>(json, settings);
            Assert.That(copy[Key.Coins], Is.EqualTo(7));
            Assert.That(copy[Key.Gems], Is.EqualTo(3));
        }

        [TestCase("{\"Cash\":7,\"8\":3}")]
        [TestCase("[{\"key\":99,\"name\":\"Coins\",\"value\":7},{\"key\":8,\"name\":\"OldGems\",\"value\":3}]")]
        public void MapReadsNamesAliasesAndNumericKeys(string json) {
            var map = JsonConvert.DeserializeObject<Map>(json, Settings());
            Assert.That(map[Key.Coins], Is.EqualTo(7));
            Assert.That(map[Key.Gems], Is.EqualTo(3));
        }

        [Test] public void NullMapDoesNotCallItsFactory() {
            var settings = new JsonSerializerSettings { Converters = { new EnumMapJsonConverter<Map, Key, int>(() => throw new InvalidOperationException("Factory must not run")) } };
            Assert.That(JsonConvert.DeserializeObject<Map>("null", settings), Is.Null);
            Assert.That(JsonConvert.SerializeObject(null, typeof(Map), settings), Is.EqualTo("null"));
        }

        [Test] public void MapReadCreatesAFreshInstanceInsteadOfMutatingExistingData() {
            var converter = new EnumMapJsonConverter<Map, Key, int>(() => new Map("fresh"));
            var old = new Map("old") { [Key.Coins] = 12 };
            using var reader = new JsonTextReader(new StringReader("{\"Coins\":7}"));
            reader.Read();
            var map = (Map)converter.ReadJson(reader, typeof(Map), old, JsonSerializer.Create(Settings()));
            Assert.That(map, Is.Not.SameAs(old));
            Assert.That(map[Key.Coins], Is.EqualTo(7));
            Assert.That(old[Key.Coins], Is.EqualTo(12));
        }

        [Test] public void MapConverterOnlyHandlesItsExactDeclaredType() {
            var converter = new EnumMapJsonConverter<EnumMap<Key, int>, Key, int>(() => new EnumMap<Key, int>());
            Assert.That(converter.CanConvert(typeof(EnumMap<Key, int>)), Is.True);
            Assert.That(converter.CanConvert(typeof(Map)), Is.False);
            Assert.That(converter.CanConvert(typeof(OtherMap)), Is.False);
            Assert.That(converter.CanConvert(typeof(EnumMap<Key, string>)), Is.False);
        }

        [Test] public void MissingFactoryFailsAtConfiguration() {
            Assert.Throws<ArgumentNullException>(() => new EnumMapJsonConverter<Map, Key, int>(null));
        }

        [Test] public void NullFactoryResultFailsClearly() {
            var settings = new JsonSerializerSettings { Converters = { new EnumMapJsonConverter<Map, Key, int>(() => null) } };
            StringAssert.Contains("factory must return", Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<Map>("[]", settings)).Message);
        }

        [Test] public void FactoryResultCannotSubstituteADerivedType() {
            var settings = new JsonSerializerSettings { Converters = { new EnumMapJsonConverter<EnumMap<Key, int>, Key, int>(() => new Map("wrong")) } };
            Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<EnumMap<Key, int>>("[]", settings));
        }

        [TestCase("42")]
        [TestCase("true")]
        [TestCase("\"text\"")]
        public void MapRejectsAnInvalidJsonShape(string json) {
            Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<Map>(json, Settings()));
        }

        [Test] public void FactoryExceptionsRemainVisible() {
            var settings = new JsonSerializerSettings { Converters = { new EnumMapJsonConverter<Map, Key, int>(() => throw new InvalidOperationException("Factory failed")) } };
            StringAssert.Contains("Factory failed", Assert.Throws<InvalidOperationException>(() => JsonConvert.DeserializeObject<Map>("[]", settings)).Message);
        }
    }
}