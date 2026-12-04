using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace RiseOn.Serializables {
    internal static class SerTypeCache {
        private static readonly Dictionary<(string, string, string), Type> types = new();

        internal static Type Resolve(string localName, string namespaceName, string assemblyName) {
            var key = (localName ?? string.Empty, namespaceName ?? string.Empty, assemblyName ?? string.Empty);
            lock (types) {
                if (types.TryGetValue(key, out var cached)) return cached;
                Type type = null;
                if (key.Item1.Length > 0 && key.Item3.Length > 0) {
                    try {
                        var fullName = key.Item2.Length is 0 ? key.Item1 : key.Item2 + "." + key.Item1;
                        type = Type.GetType(fullName + ", " + key.Item3, false, false);
                        if (type != null) {
                            Split(type, out var local, out var space, out var assembly);
                            if (local != key.Item1 || space != key.Item2 || assembly != key.Item3) type = null;
                        }
                    } catch (ArgumentException) {
                        // Malformed serialized names remain missing, without changing their identity.
                    } catch (TypeLoadException) {
                    } catch (FileNotFoundException) {
                    } catch (FileLoadException) {
                    } catch (BadImageFormatException) {
                    }
                }

                types.Add(key, type);
                return type;
            }
        }

        internal static void Split(Type type, out string local, out string space, out string assembly) {
            if (type == null) {
                local = space = assembly = string.Empty;
                return;
            }
            if (type.IsGenericParameter || type.FullName == null) throw new ArgumentException("Use a named type.", nameof(type));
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
            lock (types) types.Clear();
        }
    }
}