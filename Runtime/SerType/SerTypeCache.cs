using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine;

namespace RiseOn.Serializables {
    internal static class SerTypeCache {
        internal static ConcurrentDictionary<(string, string, string, string), Type> types = new();

        static SerTypeCache() { AppDomain.CurrentDomain.AssemblyLoad += (_, _) => Reset(); }

        internal static Type Resolve(string localName, string namespaceName, string assemblyName, string typeShape = null) {
            var key = (localName ?? string.Empty, namespaceName ?? string.Empty, assemblyName ?? string.Empty, typeShape ?? string.Empty);
            var cache = Volatile.Read(ref types);
            if (cache.TryGetValue(key, out var cached)) return cached;
            // Reflection can take Mono's loader lock. Never run it under a cache lock that an AssemblyLoad callback needs.
            Type type = null;
            if (key.Item1.Length is > 0 && key.Item3.Length is > 0) {
                try {
                    var fullName = key.Item2.Length is 0 ? key.Item1 : key.Item2 + "." + key.Item1;
                    type = key.Item4.Length is 0 ? Named(fullName, key.Item3) : Decode(JsonUtility.FromJson<Shape>(key.Item4));
                    if (type is not null) {
                        Split(type, out var local, out var space, out var assembly);
                        if (local != key.Item1 || space != key.Item2 || assembly != key.Item3 || Encode(type) != key.Item4) type = null;
                    }
                } catch (ArgumentException) {
                    // Malformed serialized names remain missing, without changing their identity.
                } catch (TypeLoadException) {
                } catch (FileNotFoundException) {
                } catch (FileLoadException) {
                } catch (BadImageFormatException) {
                }
            }
            // A concurrent assembly load may have replaced this generation; publishing into the old one is harmless.
            cache.TryAdd(key, type);
            return type;

            static Type Decode(Shape shape) {
                if (shape?.Nodes is null || shape.Nodes.Length is 0) return null;
                return Build(0, shape.Nodes, new HashSet<int>());

                static Type Build(int index, Node[] nodes, HashSet<int> active) {
                    if (index is < 0 || index >= nodes.Length || nodes[index] is not { } node || !active.Add(index)) return null;
                    try {
                        if (node.Kind is 0) {
                            if (string.IsNullOrEmpty(node.Definition) || string.IsNullOrEmpty(node.Assembly) || node.Arguments is null) return null;
                            var definition = Named(node.Definition, node.Assembly);
                            if (definition is null || definition.HasElementType || definition.IsGenericType && !definition.IsGenericTypeDefinition) return null;
                            if (node.Arguments.Length is 0) return definition;
                            var arguments = node.Arguments.Select(argument => Build(argument, nodes, active)).ToArray();
                            return definition.IsGenericTypeDefinition && arguments.All(argument => argument is not null) ? definition.MakeGenericType(arguments) : null;
                        }
                        var element = Build(node.Element, nodes, active);
                        if (element is null) return null;
                        return node.Kind switch {
                            1 when node.Rank is 1 => element.MakeArrayType(),
                            2 when node.Rank is >= 1 and <= 32 => element.MakeArrayType(node.Rank),
                            3 when node.Rank is 0 => element.MakeByRefType(),
                            4 when node.Rank is 0 => element.MakePointerType(),
                            _ => null
                        };
                    } finally { active.Remove(index); }
                }
            }

            // Set Name directly so bracket characters stay literal. Reflection stays outside the cache lock.
            // Emitted assemblies must still bind through the loader, matching the released resolver.
            static Type Named(string name, string assembly) {
                var matches = AppDomain.CurrentDomain.GetAssemblies().Where(value => value.GetName().Name == assembly).ToArray();
                var exact = matches.Length is 1 && !matches[0].IsDynamic ? matches[0] : Assembly.Load(new AssemblyName { Name = assembly });
                return exact.GetName().Name == assembly ? exact.GetType(name, false, false) : null;
            }
        }

        internal static string Encode(Type type) {
            if (type is null || !type.HasElementType && (!type.IsGenericType || type.IsGenericTypeDefinition)) return string.Empty;
            var nodes = new List<Node>();
            Add(type, nodes);
            return JsonUtility.ToJson(new Shape { Nodes = nodes.ToArray() });

            static int Add(Type value, List<Node> nodes) {
                var index = nodes.Count;
                var node = new Node(); nodes.Add(node);
                if (value.HasElementType) {
                    node.Kind = value.IsArray ? value == value.GetElementType().MakeArrayType() ? 1 : 2 : value.IsByRef ? 3 : 4;
                    node.Rank = value.IsArray ? value.GetArrayRank() : 0;
                    node.Element = Add(value.GetElementType(), nodes);
                } else {
                    node.Assembly = value.Assembly.GetName().Name;
                    node.Definition = (value.IsGenericType ? value.GetGenericTypeDefinition() : value).FullName;
                    node.Arguments = value.IsGenericType && !value.IsGenericTypeDefinition ? value.GetGenericArguments().Select(argument => Add(argument, nodes)).ToArray() : Array.Empty<int>();
                }
                return index;
            }
        }

        [Serializable] private sealed class Shape { public Node[] Nodes; }
        [Serializable] private sealed class Node {
            public int Kind;
            public string Assembly;
            public string Definition;
            public int[] Arguments;
            public int Element;
            public int Rank;
        }

        internal static void Split(Type type, out string local, out string space, out string assembly) {
            if (type is null) {
                local = space = assembly = string.Empty;
                return;
            }
            if (type.IsGenericParameter || type.FullName is null) throw new ArgumentException("Use a named type.", nameof(type));
            var named = type;
            while (named.HasElementType) named = named.GetElementType();
            space = named.Namespace ?? string.Empty;
            assembly = type.Assembly.GetName().Name;
            var name = Name(type);
            local = space.Length is 0 ? name : name[(space.Length + 1)..];

            static string Name(Type type) {
                if (type.IsArray) return Name(type.GetElementType()) + (type.GetArrayRank() is 1 ? type == type.GetElementType().MakeArrayType() ? "[]" : "[*]" : "[" + new string(',', type.GetArrayRank() - 1) + "]");
                if (type.IsByRef) return Name(type.GetElementType()) + "&";
                if (type.IsPointer) return Name(type.GetElementType()) + "*";
                if (!type.IsGenericType || type.IsGenericTypeDefinition) return type.FullName;
                return type.GetGenericTypeDefinition().FullName + "[[" + string.Join("],[", type.GetGenericArguments().Select(argument => Name(argument) + ", " + argument.Assembly.GetName().Name)) + "]]";
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() {
            Interlocked.Exchange(ref types, new ConcurrentDictionary<(string, string, string, string), Type>());
        }
    }
}