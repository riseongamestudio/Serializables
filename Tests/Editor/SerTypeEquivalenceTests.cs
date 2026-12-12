using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using RiseOn.Serializables.Editor;
using NUnit.Framework;
namespace RiseOn.Serializables.Tests {
    [EditorResources]
    public sealed class SerTypeEquivalenceTests {
        [Test] public void UnbindableDynamicAssemblyDoesNotExpandReleasedResolution() {
            var assembly = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(new System.Reflection.AssemblyName { Name = "Unbindable" + Guid.NewGuid().ToString("N") }, System.Reflection.Emit.AssemblyBuilderAccess.Run);
            var type = assembly.DefineDynamicModule("Types").DefineType("Generated.Plain", System.Reflection.TypeAttributes.Public).CreateType();
            var identity = new SerType(type);
            Assert.That(Type.GetType(identity.ToString(), false, false), Is.Null);
            Assert.That(identity.Type, Is.Null);
        }

        [Test] public void ColdFrameworkIdentitiesResolveBeforeTheLegacyLoaderRuns() {
            foreach (var entry in new[] { ("System.Data", "DataTable", "System.Data"), ("System.IO.Compression.FileSystem", "ZipFile", "System.IO.Compression"), ("System.Transactions", "Transaction", "System.Transactions") }) {
                var current = new SerType(entry.Item2, entry.Item3, entry.Item1).Type;
                var previous = Type.GetType(entry.Item3 + "." + entry.Item2 + ", " + entry.Item1, false, false);
                Assert.That(current, Is.SameAs(previous), entry.Item1); Assert.That(previous, Is.Not.Null);
            }
        }
        private const int CorpusShardCount = 8;
        private static IEnumerable<int> CorpusShards => Enumerable.Range(0, CorpusShardCount);
        private Type[] namedTypes;

        [TestCaseSource(nameof(CorpusShards))]
        public void EveryLoadedNamedTypeMatchesTheReleasedResolver(int shard) {
            // Snapshot the loaded corpus once. Each case checks a disjoint stride, so
            // no case has to run the cold loader for the entire Editor domain.
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var corpus = namedTypes ??= AppDomain.CurrentDomain.GetAssemblies().SelectMany(SerTypeCatalog.GetTypes)
                .Where(type => type.FullName is not null && !type.IsGenericParameter).ToArray();
            Assert.That(corpus.Length, Is.GreaterThan(1000));
            var visited = 0;
            var count = 0;
            for (var index = shard; index < corpus.Length; index += CorpusShardCount) {
                var identity = new SerType(corpus[index]);
                var text = identity.ToString();
                var previous = Type.GetType(text, false, false);
                // 3.0.1 also rejected forwarders whose canonical identity differed from the stored keys.
                if (previous is not null && new SerType(previous) != identity) previous = null;
                var current = identity.Type;
                var oldValue = new SerType(identity.LocalName, identity.NamespaceName, identity.AssemblyName);
                var constrained = new SerType<object>(identity.LocalName, identity.NamespaceName, identity.AssemblyName);
                var previousConstrained = previous is not null && typeof(object).IsAssignableFrom(previous) ? previous : null;
                // Avoid building NUnit constraints on the success path for every type.
                if (!ReferenceEquals(current, previous)) Assert.That(current, Is.SameAs(previous), text);
                if (oldValue != identity || oldValue.GetHashCode() != identity.GetHashCode() || oldValue.ToString() != text)
                    Assert.Fail("Serialized identity did not round-trip: " + text);
                var constrainedType = constrained.Type;
                if (!ReferenceEquals(constrainedType, previousConstrained)) Assert.That(constrainedType, Is.SameAs(previousConstrained), text);
                visited++;
                if (previous is null) continue;
                if (identity.IsMissing || identity.IsNull) Assert.Fail("A resolved identity was marked missing or null: " + text);
                count++;
            }
            TestContext.WriteLine($"SER_EQUIVALENCE shard={shard} shards={CorpusShardCount} corpus={corpus.Length} visited={visited} matched={count} ms={timer.ElapsedMilliseconds}");
            Assert.That(count, Is.GreaterThan(1000 / CorpusShardCount));
        }
        [Test] public void PlainYamlCorpusMatchesTheReleasedScanner() {
            var count = 0;
            foreach (var path in Directory.EnumerateFiles("Assets", "*", SearchOption.AllDirectories).Where(path => path.EndsWith(".unity") || path.EndsWith(".prefab") || path.EndsWith(".asset"))) {
                var yaml = File.ReadAllText(path);
                if (!yaml.StartsWith("%YAML", StringComparison.Ordinal)) continue;
                var old = LegacyScan(yaml).ToArray(); var current = SerTypeLinker.Scan(yaml).ToArray();
                Assert.That(current, Is.EqualTo(old), path); count++;
            }
            UnityEngine.Debug.Log("SER_YAML_EQUIVALENCE files=" + count); Assert.That(count, Is.GreaterThan(0));

            static IEnumerable<SerType> LegacyScan(string yaml) {
                var lines = yaml.Replace("\r\n", "\n").Split('\n');
                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                var indent = -1;
                for (var i = 0; i < lines.Length; i++) {
                    var match = Regex.Match(lines[i], $@"^(?<prefix> *(?:- )?)(?<key>{nameof(SerType.localName)}|{nameof(SerType.namespaceName)}|{nameof(SerType.assemblyName)}):(?: |$)(?<value>.*)$");
                    var currentIndent = match.Success ? match.Groups["prefix"].Length : lines[i].TakeWhile(character => character is ' ').Count();
                    if (match.Success) {
                        var key = match.Groups["key"].Value;
                        if (currentIndent != indent || fields.ContainsKey(key)) fields.Clear();
                        indent = currentIndent;
                        var scalar = match.Groups["value"].Value;
                        while (i + 1 < lines.Length && lines[i + 1].Length > 0 && lines[i + 1].TakeWhile(character => character is ' ').Count() > indent) {
                            scalar += " " + lines[++i].Trim();
                        }
                        fields[key] = SerTypeLinker.Scalar(scalar);
                        if (fields.Count is 3) {
                            yield return new SerType(fields[nameof(SerType.localName)], fields[nameof(SerType.namespaceName)], fields[nameof(SerType.assemblyName)]);
                            fields.Clear();
                        }
                    } else if (!string.IsNullOrWhiteSpace(lines[i]) && currentIndent <= indent) fields.Clear();
                }
            }
        }


    }
}