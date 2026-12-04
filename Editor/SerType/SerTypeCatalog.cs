using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using RiseOn.Utils.Editor.SearchWindow;
using Sirenix.Utilities;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.Build;
using UnityEngine;
using Assembly = System.Reflection.Assembly;
using Object = UnityEngine.Object;

namespace RiseOn.Serializables.Editor {
    internal static class SerTypeCatalog {
        private static Type[] allTypes;
        private static HashSet<string> playerNames;
        private static Dictionary<Type, MonoScript> scripts;
        private static Dictionary<(string, string, string), Type[]> migrations;
        private static Dictionary<(string, string), string[]> scriptPaths;

        internal sealed class BuildTargetChanged : IActiveBuildTargetChanged {
            public int callbackOrder => 0;
            public void OnActiveBuildTargetChanged(BuildTarget previousTarget, BuildTarget newTarget) {
                allTypes = null;
                playerNames = null;
                scripts = null;
                migrations = null;
                scriptPaths = null;
            }
        }

        internal static IReadOnlyList<Type> AllTypes => allTypes ??= AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsDynamic).SelectMany(GetTypes).ToArray();

        internal static Type[] GetTypes(Assembly assembly) {
            try {
                return assembly.GetTypes();
            } catch (ReflectionTypeLoadException exception) {
                Debug.LogWarning($"SerType: {assembly.GetName().Name} could not load every type. {string.Join("; ", exception.LoaderExceptions.Select(error => error.Message))}");
                return exception.Types.Where(type => type != null).ToArray();
            }
        }

        private static HashSet<string> PlayerNames {
            get {
                if (playerNames != null) return playerNames;
                playerNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var assembly in CompilationPipeline.GetAssemblies(AssembliesType.Player)) {
                    playerNames.Add(assembly.name);
                    foreach (var path in assembly.compiledAssemblyReferences) playerNames.Add(Path.GetFileNameWithoutExtension(path));
                }
                return playerNames;
            }
        }

        internal static bool IsPlayerType(Type type) {
            if (type == null || !PlayerNames.Contains(type.Assembly.GetName().Name)) return false;
            if (type.HasElementType) return IsPlayerType(type.GetElementType());
            return !type.IsGenericType || type.GetGenericArguments().All(argument => argument.IsGenericParameter || IsPlayerType(argument));
        }

        internal static bool CanPick(Type type, Type contract, ReferenceTypePolicyAttribute policy) {
            return ReferenceTypeFilter.Allows(type, contract, policy) && !type.ContainsGenericParameters
                   && (!type.IsGenericType || type == contract) && !type.IsPointer && !type.IsByRef
                   && !type.IsDefined(typeof(CompilerGeneratedAttribute), false) && IsPlayerType(type);
        }

        internal static Type[] Candidates(Type contract, ReferenceTypePolicyAttribute policy) {
            var offered = contract.IsGenericType ? AllTypes.Concat(new[] { contract }) : AllTypes;
            return offered.Where(type => CanPick(type, contract, policy)).Distinct().OrderBy(type => type.Namespace, StringComparer.Ordinal)
                .ThenBy(type => type.FullName, StringComparer.Ordinal).ThenBy(type => type.Assembly.GetName().Name, StringComparer.Ordinal).ToArray();
        }

        internal static Type[] Migrations(SerType value, Type contract, ReferenceTypePolicyAttribute policy, IEnumerable<Type> source = null) {
            if (!value.IsMissing) return Array.Empty<Type>();
            migrations ??= AllTypes.Where(type => !type.ContainsGenericParameters)
                .SelectMany(type => type.GetCustomAttributes<SerTypeMigrateFromAttribute>(false).Select(attribute => (type, attribute)))
                .GroupBy(item => (item.attribute.LocalName, item.attribute.NamespaceName, item.attribute.AssemblyName))
                .ToDictionary(group => group.Key, group => group.Select(item => item.type).Distinct().OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray());
            var offered = source == null
                ? migrations.TryGetValue((value.LocalName, value.NamespaceName, value.AssemblyName), out var found) ? found : Array.Empty<Type>()
                : source.Where(type => !type.ContainsGenericParameters && type.GetCustomAttributes<SerTypeMigrateFromAttribute>(false)
                    .Any(attribute => attribute.LocalName == value.LocalName && attribute.NamespaceName == value.NamespaceName && attribute.AssemblyName == value.AssemblyName));
            return offered.Where(type => ReferenceTypeFilter.Allows(type, contract, policy)).Distinct().OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray();
        }

        internal static Type[] ScriptTypes(string path, Type contract, ReferenceTypePolicyAttribute policy) {
            var assemblyName = Path.GetFileNameWithoutExtension(CompilationPipeline.GetAssemblyNameFromScriptPath(path));
            var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(item => item.GetName().Name == assemblyName);
            return MatchScript(assembly == null ? Array.Empty<Type>() : GetTypes(assembly), Path.GetFileNameWithoutExtension(path), contract, policy);
        }

        internal static Type[] MatchScript(IEnumerable<Type> source, string fileName, Type contract, ReferenceTypePolicyAttribute policy) {
            return source.Where(type => !type.IsNested && !type.IsGenericType && type.Name == fileName
                && ReferenceTypeFilter.Allows(type, contract, policy)).Distinct().OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray();
        }

        internal static Type[] Drop(IEnumerable<Object> objects, Type contract, ReferenceTypePolicyAttribute policy) {
            var types = new List<Type>();
            foreach (var value in objects) {
                if (value == null) continue;
                if (value is MonoScript) {
                    types.AddRange(ScriptTypes(AssetDatabase.GetAssetPath(value), contract, policy));
                } else if (ReferenceTypeFilter.Allows(value.GetType(), contract, policy)) {
                    types.Add(value.GetType());
                } else if (value is GameObject gameObject) {
                    types.AddRange(gameObject.GetComponents<Component>().Where(component => component != null)
                        .Select(component => component.GetType()).Where(type => ReferenceTypeFilter.Allows(type, contract, policy)));
                }
            }
            return types.Distinct().ToArray();
        }

        internal static MonoScript Script(Type type) {
            if (type == null) return null;
            while (type.HasElementType) type = type.GetElementType();
            while (type.DeclaringType != null) type = type.DeclaringType;
            if (type.IsGenericType) type = type.GetGenericTypeDefinition();
            scripts ??= new Dictionary<Type, MonoScript>();
            if (scripts.TryGetValue(type, out var cached)) return cached;
            var name = type.Name.Split('`')[0];
            scriptPaths ??= CompilationPipeline.GetAssemblies(AssembliesType.Editor)
                .SelectMany(assembly => assembly.sourceFiles.Select(path => (assembly.name, path)))
                .GroupBy(item => (item.name, Path.GetFileNameWithoutExtension(item.path)))
                .ToDictionary(group => group.Key, group => group.Select(item => item.path).Distinct().OrderBy(path => path, StringComparer.Ordinal).ToArray());
            var script = scriptPaths.TryGetValue((type.Assembly.GetName().Name, name), out var paths) && paths.Length is 1
                ? AssetDatabase.LoadAssetAtPath<MonoScript>(paths[0]) : null;
            scripts.Add(type, script);
            return script;
        }

        internal static string Tooltip(SerType value, Type resolved = null, bool incompatible = false) {
            if (value.LocalName.Length is 0 && !value.IsMissing) return "No type selected.";
            var type = incompatible ? null : resolved ?? value.Type;
            var script = Script(type);
            return $"{value.LocalName}\nNamespace: {value.NamespaceName}\nAssembly: {value.AssemblyName}\n"
                + (type == null ? "The exact stored identity cannot be resolved, or is incompatible with the field. The stored strings are unchanged."
                    : script == null ? "No unique script named after the outermost type exists in this assembly; ping and open are unavailable."
                    : "Click to ping the script; double-click to open it.");
        }

        internal static IEnumerable<SearchChoice<Type>> Choices(IEnumerable<Type> types, bool folders) {
            foreach (var type in types) {
                var value = new SerType(type);
                var name = type.GetNiceName();
                var assembly = type.Assembly.GetName().Name;
                var space = type.Namespace ?? string.Empty;
                var path = (folders && space.Length > 0 ? space.Replace('.', '/') + "/" : string.Empty)
                    + name + " <color=#888888>« " + (!folders && space.Length > 0 ? space + " « " : string.Empty) + assembly;
                yield return new SearchChoice<Type>(path, type,
                    labelSearch: Escape(name) + " <color=#888888>« " + Escape(space) + " « " + Escape(assembly) + "</color>", tooltip: $"{value.LocalName}\nNamespace: {value.NamespaceName}\nAssembly: {value.AssemblyName}");
            }

            static string Escape(string text) {
                return text.Contains('<') ? "<noparse>" + text + "</noparse>" : text;
            }
        }
    }
}