using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace GoodForBusiness.Tests;

/// <summary>
/// Guard: a NetworkVariable or NetworkList of a type the game's Netcode has no serializer for throws on every spawn
/// (this broke grown slimes with Vector4 and Vector3). The test reads the built mod DLL's metadata, so this project
/// still needs no reference to the mod or the game. Build the mod before running it.
/// </summary>
public class NetworkVariableTypesTests
{
    // Only the types in use at v0.1.2, which is proven in game. Do not add a type on the guess that Netcode "registers"
    // it: PR 369 added a byte and every spawn threw "Serialization has not been generated for type System.Byte".
    internal static readonly HashSet<string> Allowed = new()
    {
        "System.Boolean", "System.Int32", "System.UInt64", "System.Single",
        "Unity.Collections.FixedString128Bytes",
    };

    private static readonly string[] Holders = { "Unity.Netcode.NetworkVariable`1", "Unity.Netcode.NetworkList`1" };

    internal static List<string> Check(IEnumerable<(string Field, string Holder, string Arg)> uses)
        => uses.Where(u => Holders.Contains(u.Holder) && !Allowed.Contains(u.Arg))
               .Select(u => $"{u.Field}: {u.Holder}<{u.Arg}>").ToList();

    [Fact]
    public void CheckerRejectsByteAndNetworkList()
    {
        var bad = Check(new[]
        {
            ("A", "Unity.Netcode.NetworkVariable`1", "System.Byte"),
            ("B", "Unity.Netcode.NetworkList`1", "System.Int16"),
        });
        Assert.Equal(2, bad.Count);
    }

    [Fact]
    public void CheckerAcceptsProvenTypes()
    {
        var ok = Check(new[] { "System.Boolean", "System.Int32", "System.UInt64", "System.Single",
            "Unity.Collections.FixedString128Bytes" }.Select(t => ("A", "Unity.Netcode.NetworkVariable`1", t)));
        Assert.Empty(ok);
    }

    [Fact]
    public void CheckerRejectsVector3AndVector4()
    {
        var bad = Check(new[]
        {
            ("A", "Unity.Netcode.NetworkVariable`1", "UnityEngine.Vector4"),
            ("B", "Unity.Netcode.NetworkVariable`1", "UnityEngine.Vector3"),
            ("C", "Unity.Netcode.NetworkVariable`1", "System.Single"),
        });
        Assert.Equal(2, bad.Count);
    }

    [Fact]
    public void PluginUsesOnlyAllowedNetworkVariableTypes()
    {
        var dll = FindDll();
        Assert.True(dll != null, "GoodForBusiness.dll not found. Build the mod first: dotnet build GoodForBusiness.csproj -c Release");
        var bad = Check(ReadUses(dll!));
        Assert.True(bad.Count == 0, "These network variable types are not proven in game, so every spawn can throw 'Serialization has not been generated' " +
            "(the build and unit tests cannot see it). Use int, float, bool, ulong or FixedString128Bytes. Add a type to Allowed " +
            "only after a spawn in game proves it:\n" + string.Join("\n", bad));
    }

    private static string? FindDll()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "GoodForBusiness.csproj"))) dir = dir.Parent;
        if (dir == null) return null;
        foreach (var cfg in new[] { "Release", "Debug" })
        {
            var p = Path.Combine(dir.FullName, "bin", cfg, "netstandard2.1", "GoodForBusiness.dll");
            if (File.Exists(p)) return p;
        }
        return null;
    }

    private static List<(string, string, string)> ReadUses(string path)
    {
        using var pe = new PEReader(File.OpenRead(path));
        var md = pe.GetMetadataReader();
        var provider = new Provider(md);
        var list = new List<(string, string, string)>();
        foreach (var th in md.TypeDefinitions)
        {
            var td = md.GetTypeDefinition(th);
            foreach (var fh in td.GetFields())
            {
                var f = md.GetFieldDefinition(fh);
                string sig = f.DecodeSignature(provider, null);
                int lt = sig.IndexOf('<');
                if (lt < 0 || !sig.EndsWith(">")) continue;
                string holder = sig.Substring(0, lt);
                if (!Holders.Contains(holder)) continue;
                list.Add((md.GetString(td.Name) + "." + md.GetString(f.Name), holder, sig.Substring(lt + 1, sig.Length - lt - 2)));
            }
        }
        return list;
    }

    private sealed class Provider : ISignatureTypeProvider<string, object?>
    {
        private readonly MetadataReader _md;
        public Provider(MetadataReader md) => _md = md;
        public string GetPrimitiveType(PrimitiveTypeCode c) => "System." + c switch
        {
            PrimitiveTypeCode.Boolean => "Boolean", PrimitiveTypeCode.Char => "Char", PrimitiveTypeCode.Byte => "Byte",
            PrimitiveTypeCode.SByte => "SByte", PrimitiveTypeCode.Int16 => "Int16", PrimitiveTypeCode.UInt16 => "UInt16",
            PrimitiveTypeCode.Int32 => "Int32", PrimitiveTypeCode.UInt32 => "UInt32", PrimitiveTypeCode.Int64 => "Int64",
            PrimitiveTypeCode.UInt64 => "UInt64", PrimitiveTypeCode.Single => "Single", PrimitiveTypeCode.Double => "Double",
            _ => c.ToString(),
        };
        public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k)
        {
            var t = r.GetTypeDefinition(h);
            return r.GetString(t.Namespace) + "." + r.GetString(t.Name);
        }
        public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k)
        {
            var t = r.GetTypeReference(h);
            return r.GetString(t.Namespace) + "." + r.GetString(t.Name);
        }
        public string GetTypeFromSpecification(MetadataReader r, object? g, TypeSpecificationHandle h, byte k)
            => r.GetTypeSpecification(h).DecodeSignature(this, g);
        public string GetGenericInstantiation(string g, System.Collections.Immutable.ImmutableArray<string> a)
            => g + "<" + string.Join(",", a) + ">";
        public string GetSZArrayType(string e) => e + "[]";
        public string GetArrayType(string e, ArrayShape s) => e + "[]";
        public string GetByReferenceType(string e) => e + "&";
        public string GetPointerType(string e) => e + "*";
        public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
        public string GetGenericMethodParameter(object? g, int i) => "!!" + i;
        public string GetGenericTypeParameter(object? g, int i) => "!" + i;
        public string GetModifiedType(string m, string u, bool r) => u;
        public string GetPinnedType(string e) => e;
    }
}
