using System.Reflection;
using System.Reflection.Emit;
using GoodForBusiness.Logic.SoftMods;

namespace GoodForBusiness.Tests.SoftMods;

/// <summary>A fake game: which plugins are loaded (with a version) and which types they hold. Counts every type lookup.</summary>
public sealed class FakeEnvironment : IModEnvironment
{
    public Dictionary<string, string> Plugins { get; } = new();
    public Dictionary<string, Type> Types { get; } = new();
    public List<string> Lookups { get; } = new();

    public bool TryGetPlugin(string guid, out string version) => Plugins.TryGetValue(guid, out version!);

    public Type? FindType(string fullName, string? assembly)
    {
        Lookups.Add(fullName);
        return Types.TryGetValue(fullName, out var t) ? t : null;
    }

    public List<(SoftLogLevel Level, string Text)> Lines { get; } = new();
    public void Log(SoftLogLevel level, string text) => Lines.Add((level, text));
    public SoftLink Link(ModSpec spec) => new SoftLink(spec, this, Log);

    public int Warnings => Lines.Count(l => l.Level == SoftLogLevel.Warning);
    public int Infos => Lines.Count(l => l.Level == SoftLogLevel.Info);
}

/// <summary>Builds the other mod's types from its spec with Reflection.Emit, so a test needs no real mod.</summary>
public static class EmitFakes
{
    private static int _n;

    /// <summary>All types and members of the spec. omitType removes a whole type; omitMember removes one member of a type.</summary>
    public static FakeEnvironment Installed(ModSpec spec, string version = "1.2.3", string? omitType = null, (string Type, string Member)? omitMember = null)
    {
        var env = new FakeEnvironment();
        env.Plugins[spec.Guid] = version;
        var asm = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Fake" + ++_n), AssemblyBuilderAccess.Run);
        var mod = asm.DefineDynamicModule("m");
        var paramTypes = new Dictionary<string, Type>();
        foreach (var ts in spec.Types)
        {
            if (ts.FullName == omitType) continue;
            var tb = mod.DefineType(ts.FullName, TypeAttributes.Public | TypeAttributes.Class);
            tb.DefineDefaultConstructor(MethodAttributes.Public);
            foreach (var ms in ts.Members)
            {
                if (omitMember is { } o && o.Type == ts.FullName && o.Member == ms.Name) continue;
                switch (ms.Kind)
                {
                    case MemberKind.Field:
                    case MemberKind.FieldOrProperty:
                        tb.DefineField(ms.Name, typeof(object), FieldAttributes.Public | FieldAttributes.Static);
                        break;
                    case MemberKind.Property:
                        var pb = tb.DefineProperty(ms.Name, PropertyAttributes.None, typeof(object), null);
                        var get = tb.DefineMethod("get_" + ms.Name, MethodAttributes.Public | MethodAttributes.SpecialName, typeof(object), Type.EmptyTypes);
                        var il = get.GetILGenerator(); il.Emit(OpCodes.Ldnull); il.Emit(OpCodes.Ret);
                        pb.SetGetMethod(get);
                        break;
                    case MemberKind.Method:
                        Type[] ps = Type.EmptyTypes;
                        if (ms.Param != null)
                        {
                            if (!paramTypes.TryGetValue(ms.Param, out var pt))
                                paramTypes[ms.Param] = pt = mod.DefineType(ms.Param, TypeAttributes.Public).CreateType()!;
                            ps = new[] { pt };
                        }
                        var mb = tb.DefineMethod(ms.Name, MethodAttributes.Public, typeof(void), ps);
                        var il2 = mb.GetILGenerator(); il2.Emit(OpCodes.Ret);
                        break;
                    case MemberKind.Constructor:
                        break;
                }
            }
            env.Types[ts.FullName] = tb.CreateType()!;
        }
        return env;
    }
}
