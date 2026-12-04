using System;
using System.Collections.Generic;
using RiseOn.Serializables;
using RiseOn.Utils;
using Sirenix.OdinInspector;
using UnityEngine;

namespace PolicyFixture {
    public interface IReward { }
    public interface IAllowed { }
    public interface IChildMarker : IAllowed { }
    public interface IOther { }
    [Serializable] public class Coin : IReward, IAllowed { public int Amount; }
    [Serializable] public class DerivedCoin : Coin, IChildMarker { }
    [Serializable] public class FixedReward : IReward { public int Amount = -1; public FixedReward(int amount) { Amount = amount; } }
    [Serializable] public class Item : IReward { public string Id; }
    [Serializable] public abstract class AbstractReward : IReward, IAllowed { }
    [Serializable] public class GenericReward<T> : IReward, IAllowed { }
    public class NotSerializable : IReward, IAllowed { }
    [Serializable] public class WrongContract : IAllowed { }
    [Serializable] public class Other : IOther { }
    [Serializable] public class Branch : IReward, IAllowed {
        [SerializeField] public SerRef<IReward> Child;
        [SerializeReference] public IOther Unrelated;
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(Item))] public IReward Override;
    }
    public sealed class LeafPolicyAttribute : ReferenceTypePolicyAttribute {
        public LeafPolicyAttribute() : base(typeof(IReward)) { }
        public override bool Allows(Type type) { return typeof(Coin).IsAssignableFrom(type); }
    }
    public class PolicyTarget : ScriptableObject {
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(IAllowed))] public IReward Direct;
        [SerializeField, AllowedReferenceTypes(typeof(IReward), typeof(Coin))] public SerRef<IReward> Wrapped;
        [SerializeField, AllowedReferenceTypes(typeof(IReward), typeof(IAllowed))] public ListSerRef<IReward> List = new();
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(Item))] public IReward Separate;
        [SerializeReference] public IReward Unrestricted;
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(FixedReward)), PolymorphicDrawerSettings(NonDefaultConstructorPreference = NonDefaultConstructorPreference.PreferUninitialized)] public IReward Fixed;
        [SerializeField, AllowedReferenceTypes(typeof(IReward), typeof(FixedReward)), PolymorphicDrawerSettings(NonDefaultConstructorPreference = NonDefaultConstructorPreference.PreferUninitialized)] public SerRef<IReward> FixedWrapped;
        [SerializeField, AllowedReferenceTypes(typeof(IReward), typeof(FixedReward)), PolymorphicDrawerSettings(NonDefaultConstructorPreference = NonDefaultConstructorPreference.PreferUninitialized)] public ListSerRef<IReward> FixedList = new() { null };
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(FixedReward)), PolymorphicDrawerSettings(NonDefaultConstructorPreference = NonDefaultConstructorPreference.ConstructIdeal)] public IReward FixedIdeal;
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(FixedReward)), PolymorphicDrawerSettings(NonDefaultConstructorPreference = NonDefaultConstructorPreference.Exclude)] public IReward FixedExcluded;
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(FixedReward)), PolymorphicDrawerSettings(CreateInstanceFunction = nameof(CreateReward))] public IReward FixedFactory;
        private object CreateReward(Type type) { return new FixedReward(37); }
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(FixedReward)), PolymorphicDrawerSettings(NonDefaultConstructorPreference = NonDefaultConstructorPreference.LogWarning)] public IReward FixedWarning;
        [SerializeReference, LeafPolicy] public IReward Custom;
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(IAllowed)), TypeFilter(nameof(ExistingTypes))] public IReward Intersection;
        private Type[] ExistingTypes() { return new[] { typeof(DerivedCoin), typeof(Item) }; }
        [SerializeReference, AllowedReferenceTypes(typeof(IReward), typeof(Coin))] public List<IReward> DirectList = new() { new Coin() };
        [SerializeReference, AllowGenerics, AllowedReferenceTypes(typeof(IReward), typeof(Coin))] public IReward Generic;
    }
}