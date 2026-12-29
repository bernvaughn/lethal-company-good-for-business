using System.Collections.Generic;

namespace GoodForBusiness.Logic.SoftMods
{
    public enum MemberKind { Field, Property, FieldOrProperty, Method, Constructor }

    /// <summary>One member of another mod's type that this mod reads. Strings only, so it compiles without game types.</summary>
    public sealed class MemberSpec
    {
        public string Name { get; }
        public MemberKind Kind { get; }
        public bool Optional { get; }
        public string? Param { get; }

        public MemberSpec(string name, MemberKind kind, bool optional = false, string? param = null)
        {
            Name = name;
            Kind = kind;
            Optional = optional;
            Param = param;
        }

        public override string ToString() => Name;
    }

    public sealed class TypeSpec
    {
        public string FullName { get; }
        public string? Assembly { get; }
        public bool Optional { get; }
        public IReadOnlyList<MemberSpec> Members { get; }

        public TypeSpec(string fullName, string? assembly, bool optional, params MemberSpec[] members)
        {
            FullName = fullName;
            Assembly = assembly;
            Optional = optional;
            Members = members;
        }
    }

    /// <summary>An optional mod: its plugin GUID, a display name, the feature it turns on, and the types and members that this mod reads.</summary>
    public sealed class ModSpec
    {
        public string Guid { get; }
        public string Name { get; }
        public string Feature { get; }
        public string WithoutIt { get; }
        public IReadOnlyList<TypeSpec> Types { get; }

        public ModSpec(string guid, string name, string feature, string withoutIt, params TypeSpec[] types)
        {
            Guid = guid;
            Name = name;
            Feature = feature;
            WithoutIt = withoutIt;
            Types = types;
        }
    }
}
