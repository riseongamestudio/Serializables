using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.UnityLinker;

namespace RiseOn.Serializables.Editor {
    internal sealed class SerTypeLinker : IUnityLinkerProcessor {
        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data) {
            var paths = AssetDatabase.GetAllAssetPaths().Where(path => Path.GetExtension(path) is ".asset" or ".prefab" or ".unity");
            var types = new HashSet<Type>();
            foreach (var path in paths) {
                var package = path.StartsWith("Packages/", StringComparison.Ordinal) ? PackageInfo.FindForAssetPath(path) : null;
                var physical = package is null ? path : Path.Combine(package.resolvedPath, path[(package.assetPath.Length + 1)..]);
                using var reader = new StreamReader(physical);
                var header = new char[5];
                if (reader.Read(header, 0, header.Length) != header.Length || new string(header) is not "%YAML") continue;
                var yaml = reader.ReadToEnd();
                foreach (var value in Scan(yaml).Concat(ScanOverrides(yaml))) {
                    if (value.Type is not null && SerTypeCatalog.IsPlayerType(value.Type)) types.Add(value.Type);
                }
            }
            var output = Path.GetFullPath("Library/SerType/link.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, Xml(types));
            return output;
        }

        internal static string Xml(IEnumerable<Type> types) {
            var preserved = new HashSet<Type>();
            foreach (var type in types) Add(type, preserved);
            return new XDocument(new XElement("linker", preserved.OrderBy(type => type.Assembly.GetName().Name, StringComparer.Ordinal)
                .ThenBy(type => type.FullName, StringComparer.Ordinal).GroupBy(type => type.Assembly.GetName().Name)
                .Select(group => new XElement("assembly", new XAttribute("fullname", group.Key), group.Select(type =>
                    new XElement("type", new XAttribute("fullname", type.FullName.Replace('+', '/')), new XAttribute("preserve", "all"))))))).ToString();

            static void Add(Type type, HashSet<Type> preserved) {
                if (type is null || type.IsGenericParameter) return;
                if (type.HasElementType) { Add(type.GetElementType(), preserved); return; }
                if (type.IsGenericType && !type.IsGenericTypeDefinition) {
                    Add(type.GetGenericTypeDefinition(), preserved);
                    foreach (var argument in type.GetGenericArguments()) Add(argument, preserved);
                } else preserved.Add(type);
            }
        }

        // Unity emits serialized strings as plain, single-quoted, or double-quoted YAML scalars.
        internal static IEnumerable<SerType> Scan(string yaml) {
            var lines = yaml.Replace("\r\n", "\n").Split('\n');
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            var indent = -1;
            for (var i = 0; i < lines.Length; i++) {
                var match = Regex.Match(lines[i], $@"^(?<prefix> *(?:- )?)(?<key>{nameof(SerType.localName)}|{nameof(SerType.namespaceName)}|{nameof(SerType.assemblyName)}|{nameof(SerType.typeShape)}):(?: |$)(?<value>.*)$");
                var currentIndent = match.Success ? match.Groups["prefix"].Length : lines[i].TakeWhile(character => character is ' ').Count();
                var key = match.Groups["key"].Value;
                if (fields.Count is > 0 && (match.Success ? currentIndent != indent || fields.ContainsKey(key) : !string.IsNullOrWhiteSpace(lines[i]) && currentIndent <= indent)) {
                    if (Identity(fields) is { } previous) yield return previous;
                    fields.Clear();
                }
                if (!match.Success) continue;
                indent = currentIndent;
                var scalar = match.Groups["value"].Value;
                while (i + 1 < lines.Length && lines[i + 1].Length is > 0 && lines[i + 1].TakeWhile(character => character is ' ').Count() > indent) scalar += " " + lines[++i].Trim();
                fields[key] = Scalar(scalar);
            }
            if (Identity(fields) is { } last) yield return last;

            static SerType? Identity(Dictionary<string, string> fields) => fields.ContainsKey(nameof(SerType.localName)) && fields.ContainsKey(nameof(SerType.namespaceName)) && fields.ContainsKey(nameof(SerType.assemblyName))
                ? new SerType(fields[nameof(SerType.localName)], fields[nameof(SerType.namespaceName)], fields[nameof(SerType.assemblyName)], fields.GetValueOrDefault(nameof(SerType.typeShape))) : null;
        }

        // Read inherited values from persistent prefab assets, without opening scenes or instantiating scripts.
        internal static IEnumerable<SerType> ScanOverrides(string yaml) {
            foreach (var document in Regex.Split(yaml.Replace("\r\n", "\n"), @"(?m)^--- ")) {
                if (!document.StartsWith("!u!1001 ", StringComparison.Ordinal)) continue;
                var source = Regex.Match(document, @"(?m)^  m_SourcePrefab: \{fileID: -?\d+, guid: (?<guid>[a-f0-9]+), type: \d+\}$");
                if (!source.Success) continue;
                var changes = ReadChanges(document).ToArray();
                if (changes.Length is 0) continue;
                var sourcePath = AssetDatabase.GUIDToAssetPath(source.Groups["guid"].Value);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                if (prefab is null) throw new BuildFailedException($"SerType cannot read prefab source '{sourcePath}'.");
                var components = prefab.GetComponentsInChildren<MonoBehaviour>(true);
                foreach (var target in changes.GroupBy(change => (change.Guid, change.Id))) {
                    var targetPath = AssetDatabase.GUIDToAssetPath(target.Key.Guid);
                    foreach (var component in components) {
                        if (component is null) continue;
                        var original = sourcePath == targetPath ? component : PrefabUtility.GetCorrespondingObjectFromSourceAtPath(component, targetPath);
                        if (original is null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(original, out var guid, out long id) || guid != target.Key.Guid || id != target.Key.Id) continue;
                        using var serialized = new SerializedObject(component);
                        foreach (var field in target.GroupBy(change => change.Path)) {
                            var parent = serialized.FindProperty(field.Key);
                            var local = parent?.FindPropertyRelative(nameof(SerType.localName));
                            var space = parent?.FindPropertyRelative(nameof(SerType.namespaceName));
                            var assembly = parent?.FindPropertyRelative(nameof(SerType.assemblyName));
                            var values = new Dictionary<string, string>(StringComparer.Ordinal);
                            if (local?.propertyType is SerializedPropertyType.String && space?.propertyType is SerializedPropertyType.String && assembly?.propertyType is SerializedPropertyType.String) {
                                values[nameof(SerType.localName)] = local.stringValue;
                                values[nameof(SerType.namespaceName)] = space.stringValue;
                                values[nameof(SerType.assemblyName)] = assembly.stringValue;
                                values[nameof(SerType.typeShape)] = parent.FindPropertyRelative(nameof(SerType.typeShape))?.stringValue;
                            }
                            foreach (var change in field) values[change.Key] = change.Value;
                            // New list elements have no inherited property and must supply all three strings.
                            if (values.ContainsKey(nameof(SerType.localName)) && values.ContainsKey(nameof(SerType.namespaceName)) && values.ContainsKey(nameof(SerType.assemblyName))) yield return new SerType(values[nameof(SerType.localName)], values[nameof(SerType.namespaceName)], values[nameof(SerType.assemblyName)], values.GetValueOrDefault(nameof(SerType.typeShape)));
                        }
                    }
                }
            }

            static IEnumerable<(string Guid, long Id, string Path, string Key, string Value)> ReadChanges(string document) {
                var lines = document.Split('\n');
                for (var i = 0; i + 2 < lines.Length; i++) {
                    var target = Regex.Match(lines[i], @"^    - target: \{fileID: (?<id>-?\d+), guid: (?<guid>[a-f0-9]+), type: \d+\}$");
                    if (!target.Success || !lines[i + 1].StartsWith("      propertyPath: ", StringComparison.Ordinal) || !lines[i + 2].StartsWith("      value:", StringComparison.Ordinal)) continue;
                    var path = Regex.Match(Scalar(lines[i + 1][20..]), $@"^(?<path>.+)\.(?<key>{nameof(SerType.localName)}|{nameof(SerType.namespaceName)}|{nameof(SerType.assemblyName)}|{nameof(SerType.typeShape)})$");
                    if (!path.Success) continue;
                    var value = lines[i + 2][12..];
                    i += 2;
                    while (i + 1 < lines.Length && lines[i + 1].StartsWith("        ", StringComparison.Ordinal)) value += " " + lines[++i].Trim();
                    yield return (target.Groups["guid"].Value, long.Parse(target.Groups["id"].Value, System.Globalization.CultureInfo.InvariantCulture), path.Groups["path"].Value, path.Groups["key"].Value, Scalar(value));
                }
            }
        }

        internal static string Scalar(string value) {
            value = value.Trim();
            if (value.Length is 0 || value is "null" or "~") return string.Empty;
            if (value.StartsWith("'", StringComparison.Ordinal) && value.EndsWith("'", StringComparison.Ordinal)) return value[1..^1].Replace("''", "'");
            if (!value.StartsWith("\"", StringComparison.Ordinal) || !value.EndsWith("\"", StringComparison.Ordinal)) return value;
            var result = new StringBuilder();
            for (var i = 1; i < value.Length - 1; i++) {
                var character = value[i];
                if (character is not '\\') { result.Append(character); continue; }
                character = value[++i];
                if (character is 'u' or 'U' or 'x') {
                    var length = character is 'U' ? 8 : character is 'u' ? 4 : 2;
                    result.Append(char.ConvertFromUtf32(Convert.ToInt32(value.Substring(i + 1, length), 16)));
                    i += length;
                } else result.Append(character switch {
                    '0' => '\0', 'a' => '\a', 'b' => '\b', 't' => '\t', 'n' => '\n', 'v' => '\v', 'f' => '\f', 'r' => '\r',
                    'e' => '\u001b', 'N' => '\u0085', '_' => '\u00a0', 'L' => '\u2028', 'P' => '\u2029', _ => character
                });
            }
            return result.ToString();
        }
    }
}