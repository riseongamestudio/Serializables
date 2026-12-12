using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace RiseOn.Serializables.Tests {
    [EditorResources]
    public sealed class SerTypeIdentityTests {
        [Test] public void AssemblyLoadInvalidationDoesNotWaitForAnInFlightResolver() {
            AssertLockFreeReset();
            _ = new SerType(typeof(int)).Type;
            SerTypeCache.Reset();
            var oldCache = SerTypeCache.types;
            using var ready = new ManualResetEvent(false);
            using var begin = new ManualResetEvent(false);
            using var completed = new ManualResetEvent(false);
            // Warm the wait paths before modeling the loader/cache lock order.
            completed.Set(); completed.WaitOne(0); completed.Reset();
            Exception error = null;
            var worker = new Thread(() => {
                ready.Set(); begin.WaitOne();
                try { SerTypeCache.Reset(); }
                catch (Exception failure) { error = failure; }
                finally { completed.Set(); }
            }) { IsBackground = true };
            worker.Start();
            const int LivenessDeadlineMilliseconds = 600000;
            var started = ready.WaitOne(LivenessDeadlineMilliseconds);
            bool timely;
            Monitor.Enter(oldCache);
            try { begin.Set(); timely = completed.WaitOne(LivenessDeadlineMilliseconds); }
            finally { Monitor.Exit(oldCache); }
            var joined = worker.Join(LivenessDeadlineMilliseconds);
            Assert.That(started && joined, Is.True, "The bounded invalidation worker must finish.");
            Assert.That(error, Is.Null);
            TestContext.WriteLine($"SerType cache invalidation completed through the controlled event while the old generation was locked: {timely}; liveness deadline={LivenessDeadlineMilliseconds}ms.");
            Assert.That(timely, Is.True, "AssemblyLoad invalidation must not wait behind a resolver that can itself need the loader lock.");

            static void AssertLockFreeReset() {
                var codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
                    .Where(field => field.FieldType == typeof(OpCode)).Select(field => (OpCode)field.GetValue(null))
                    .ToDictionary(code => unchecked((ushort)code.Value));
                var method = ((Action)SerTypeCache.Reset).Method;
                var body = method.GetMethodBody().GetILAsByteArray();
                var atomic = false;
                for (var offset = 0; offset < body.Length;) {
                    var first = body[offset++];
                    var code = codes[first is 0xfe ? (ushort)(0xfe00 | body[offset++]) : first];
                    if (code.OperandType is OperandType.InlineMethod) {
                        var called = method.Module.ResolveMethod(BitConverter.ToInt32(body, offset));
                        Assert.That(called.DeclaringType, Is.Not.EqualTo(typeof(Monitor)), "Invalidation cannot acquire a resolver's monitor.");
                        atomic |= called.DeclaringType == typeof(Interlocked) && called.Name == nameof(Interlocked.Exchange);
                    }
                    offset += code.OperandType switch {
                        OperandType.InlineNone => 0,
                        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                        OperandType.InlineVar => 2,
                        OperandType.InlineI8 or OperandType.InlineR => 8,
                        OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(body, offset),
                        _ => 4
                    };
                }
                Assert.That(atomic, Is.True, "Publish a fresh cache generation with an atomic exchange.");
            }
        }

        [Test] public void ExactLoadedAssemblyLookupDoesNotParseSpecialAssemblyNames() {
            var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName { Name = "Ser.Identity[Name]+Equals=Tick`" }, AssemblyBuilderAccess.Run);
            var module = assembly.DefineDynamicModule("Types");
            var plain = module.DefineType("Identity.Plain", TypeAttributes.Public).CreateType();
            var box = module.DefineType("Identity.Box`1", TypeAttributes.Public); box.DefineGenericParameters("T"); var definition = box.CreateType();
            ResolveEventHandler loader = (_, request) => request.Name == new AssemblyName { Name = assembly.GetName().Name }.FullName ? assembly : null;
            AppDomain.CurrentDomain.AssemblyResolve += loader;
            try {
                foreach (var type in new[] { plain, definition, definition.MakeGenericType(typeof(int)), typeof(List<>).MakeGenericType(plain), plain.MakeArrayType(), plain.MakeByRefType(), plain.MakePointerType() }) {
                    var identity = new SerType(type);
                    SerTypeCache.Reset();
                    Assert.That(identity.Type, Is.SameAs(type), identity.ToString());
                    Assert.That(JsonUtility.FromJson<SerType>(JsonUtility.ToJson(identity)).Type, Is.SameAs(type));
                }
            } finally { AppDomain.CurrentDomain.AssemblyResolve -= loader; }
        }

        [Test] public void MissingIdentityIsInvalidatedWhenAnAssemblyLoads() {
            var name = "Ser.Late" + Guid.NewGuid().ToString("N");
            var value = new SerType("Plain", "Late", name);
            Assert.That(value.Type, Is.Null);
            var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName { Name = name }, AssemblyBuilderAccess.Run);
            var type = assembly.DefineDynamicModule("Types").DefineType("Late.Plain", TypeAttributes.Public).CreateType();
            // Dynamic fixtures need an explicit loader, just as the released binder did. An emitted
            // assembly that the binder cannot load must not become resolvable merely by being listed.
            ResolveEventHandler loader = (_, request) => request.Name == new AssemblyName { Name = name }.FullName ? assembly : null;
            AppDomain.CurrentDomain.AssemblyResolve += loader;
            try { Assert.That(value.Type, Is.SameAs(type)); }
            finally { AppDomain.CurrentDomain.AssemblyResolve -= loader; }
        }

        [Test] public void EveryConstructedShapeRoundTripsThroughSerializationAndCacheReset() {
            var basis = typeof(Dictionary<string, List<int[,]>>);
            foreach (var type in new[] { basis, basis.MakeArrayType(), basis.MakeArrayType(1), basis.MakeArrayType(3), basis.MakeArrayType().MakeArrayType(), basis.MakeByRefType(), typeof(int).MakePointerType().MakePointerType(), typeof(Dictionary<int, string>.KeyCollection) }) {
                var identity = new SerType(type);
                var json = JsonUtility.ToJson(identity);
                SerTypeCache.Reset();
                var copy = JsonUtility.FromJson<SerType>(json);
                Assert.That(copy, Is.EqualTo(identity)); Assert.That(copy.Type, Is.SameAs(type));
            }
        }

        [TestCase(typeof(int))]
        [TestCase(typeof(string))]
        [TestCase(typeof(List<>))]
        public void Plain301StorageKeepsCanonicalIdentityAndEmptyShape(Type type) {
            var current = new SerType(type);
            var plain = new SerType(current.LocalName, current.NamespaceName, current.AssemblyName);
            var generic = new SerType<object>(type);
            var plainGeneric = new SerType<object>(current.LocalName, current.NamespaceName, current.AssemblyName);
            Assert.That(current.typeShape, Is.Null.Or.Empty);
            Assert.That(plain, Is.EqualTo(current)); Assert.That(plain.GetHashCode(), Is.EqualTo(current.GetHashCode()));
            Assert.That(plainGeneric, Is.EqualTo(generic)); Assert.That(plainGeneric.GetHashCode(), Is.EqualTo(generic.GetHashCode()));
            Assert.That(plain.Type, Is.SameAs(type)); Assert.That(plainGeneric.Type, Is.SameAs(type));
            var saved = JsonUtility.ToJson(plain);
            var resaved = JsonUtility.FromJson<SerType>(saved);
            Assert.That(resaved.typeShape, Is.Null.Or.Empty); Assert.That(resaved, Is.EqualTo(current));
            Assert.That(JsonUtility.ToJson(current), Is.EqualTo(saved));
        }

        [Test] public void ConstructedCanonicalFieldsDetermineEqualityIndependentlyOfShape() {
            var seen = new Dictionary<(string, string, string), Type>();
            foreach (var type in new[] { typeof(List<int>), typeof(List<string>), typeof(Dictionary<string, List<int[,]>>), typeof(int[]), typeof(int[,]), typeof(int).MakeByRefType(), typeof(int).MakePointerType() }) {
                var value = new SerType(type);
                var fieldsOnly = new SerType(value.LocalName, value.NamespaceName, value.AssemblyName);
                var generic = new SerType<object>(value.LocalName, value.NamespaceName, value.AssemblyName, value.typeShape);
                var genericFields = new SerType<object>(value.LocalName, value.NamespaceName, value.AssemblyName);
                Assert.That(value.typeShape, Is.Not.Null.And.Not.Empty);
                Assert.That(new Dictionary<SerType, Type> { [value] = type }[fieldsOnly], Is.SameAs(type));
                Assert.That(fieldsOnly, Is.EqualTo(value)); Assert.That(fieldsOnly.GetHashCode(), Is.EqualTo(value.GetHashCode()));
                Assert.That(genericFields, Is.EqualTo(generic)); Assert.That(genericFields.GetHashCode(), Is.EqualTo(generic.GetHashCode()));
                Assert.That(new SerType(value.LocalName, value.NamespaceName, value.AssemblyName, "damaged"), Is.EqualTo(value));
                var key = (value.LocalName, value.NamespaceName, value.AssemblyName);
                Assert.That(seen.ContainsKey(key), Is.False, "Distinct constructed types have distinct canonical fields."); seen.Add(key, type);
                Assert.That(JsonUtility.FromJson<SerType>(JsonUtility.ToJson(value)).Type, Is.SameAs(type));
                if (type.IsConstructedGenericType) {
                    foreach (var argument in type.GetGenericArguments()) Assert.That(value.LocalName, Does.Contain(argument.Assembly.GetName().Name));
                }
            }
        }

        [Test] public void MalformedOrMismatchedStructureStaysMissingWithoutChangingItsData() {
            var identity = new SerType(typeof(List<int>));
            foreach (var shape in new[] { "", "broken", "{}", "{\"Nodes\":[{\"Kind\":1,\"Element\":0,\"Rank\":1}]}", identity.typeShape.Replace("System.Int32", "System.String") }) {
                var damaged = new SerType(identity.LocalName, identity.NamespaceName, identity.AssemblyName, shape);
                var json = JsonUtility.ToJson(damaged);
                Assert.That(damaged.Type, Is.Null); Assert.That(JsonUtility.ToJson(damaged), Is.EqualTo(json));
            }
        }
    }
}