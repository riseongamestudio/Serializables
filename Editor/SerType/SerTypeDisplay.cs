using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RiseOn.Serializables.Editor {
    internal static class SerTypeDisplay {
        internal static string Name(string identity, string namespaceName = null) {
            if (string.IsNullOrEmpty(identity)) return "Missing Type";
            var generic = identity.IndexOf("[[", StringComparison.Ordinal);
            if (generic < 0) {
                var end = identity.IndexOfAny(new[] { '[', '*', '&' });
                var name = end < 0 ? identity : identity[..end];
                var tail = end < 0 ? string.Empty : identity[end..];
                var alias = namespaceName == "System" ? name switch {
                    "Boolean" => "bool", "Byte" => "byte", "SByte" => "sbyte", "Char" => "char", "Decimal" => "decimal",
                    "Double" => "double", "Single" => "float", "Int32" => "int", "UInt32" => "uint", "Int64" => "long", "UInt64" => "ulong",
                    "Int16" => "short", "UInt16" => "ushort", "Object" => "object", "String" => "string", "Void" => "void", _ => null
                } : null;
                return (alias ?? Regex.Replace(name.Replace('+', '.'), @"`\d+", "")) + tail;
            }
            var head = identity[..generic];
            var arguments = new List<string>();
            var depth = 0;
            var suffix = string.Empty;
            var start = generic + 2;
            for (var i = start; i < identity.Length - 1; i++) {
                if (identity[i] is '[') depth++;
                if (identity[i] is ']') {
                    if (depth > 0) { depth--; continue; }
                    var argument = identity[start..i];
                    var comma = FindAssembly(argument);
                    if (comma >= 0) argument = argument[..comma];
                    var bracket = argument.IndexOf('[');
                    var prefix = bracket < 0 ? argument : argument[..bracket];
                    var lastDot = prefix.LastIndexOf('.');
                    var space = lastDot >= 0 ? argument[..lastDot] : string.Empty;
                    if (lastDot >= 0) argument = argument[(lastDot + 1)..];
                    arguments.Add(Name(argument, space));
                    if (identity[i + 1] is ']') { suffix = identity[(i + 2)..]; break; }
                    if (i + 2 < identity.Length && identity[i + 1] is ',' && identity[i + 2] is '[') { i += 2; start = i + 1; }
                }
            }
            var at = 0;
            return Regex.Replace(head.Replace('+', '.'), @"`(?<count>\d+)", match => {
                if (!int.TryParse(match.Groups["count"].Value, out var count)) return match.Value;
                var names = arguments.Skip(at).Take(count).ToArray();
                at += count;
                return "<" + string.Join(", ", names) + ">";
            }) + suffix;

            static int FindAssembly(string text) {
                var depth = 0;
                for (var i = 0; i < text.Length; i++) {
                    if (text[i] is '[') depth++;
                    if (text[i] is ']') depth--;
                    if (text[i] is ',' && depth is 0) return i;
                }
                return -1;
            }
        }
    }
}