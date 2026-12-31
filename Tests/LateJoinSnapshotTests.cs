using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

/// <summary>
/// A late joiner (in orbit) gets slime state from NetworkVariables. These tests check the joiner's view from the synced
/// values, and that docs/INTERNALS.md has a row for every NetworkVariable field in the built DLL. Build the mod first.
/// </summary>
public class LateJoinSnapshotTests
{
    [Fact]
    public void EveryNetworkFieldHasARowInTheLateJoinTable()
    {
        var root = FindRoot();
        Assert.True(root != null, "Repository root not found.");
        var dll = Path.Combine(root!, "bin", "Release", "netstandard2.1", "GoodForBusiness.dll");
        if (!File.Exists(dll)) dll = Path.Combine(root!, "bin", "Debug", "netstandard2.1", "GoodForBusiness.dll");
        Assert.True(File.Exists(dll), "GoodForBusiness.dll not found. Build the mod first: dotnet build GoodForBusiness.csproj -c Release");

        var text = File.ReadAllText(Path.Combine(root!, "docs", "INTERNALS.md"));
        int start = text.IndexOf("## Late join and rejoin", StringComparison.Ordinal);
        Assert.True(start >= 0, "docs/INTERNALS.md has no 'Late join and rejoin' section.");
        var section = text.Substring(start);

        var fields = ReadNetworkFields(dll);
        Assert.NotEmpty(fields);
        var missing = fields.Where(f => !section.Contains("`" + f + "`")).ToList();
        Assert.True(missing.Count == 0, "NetworkVariable fields with no row in the late-join table:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void BabySnapshotRoundTrips()
    {
        int data = BabySlimeSave.Pack(SlimeType.Medic, 7, false, 1.25f);
        Assert.True(BabySlimeSave.TryUnpack(data, out var kind, out int fed, out bool grown, out float size));
        Assert.Equal(SlimeType.Medic, kind);
        Assert.Equal(7, fed);
        Assert.False(grown);
        Assert.InRange(size, 1.2f, 1.3f);
        Assert.True(BabySlimeSave.TryUnpack(BabySlimeSave.Pack(SlimeType.Scout, 3, true), out _, out _, out bool g2));
        Assert.True(g2);
    }

    [Fact]
    public void HealthFillFromSyncedValues()
    {
        // The joiner reads Health and MaxHealth from the synced values.
        Assert.Equal(1f, SlimeHealth.Fill(10f, 10));
        Assert.Equal(0.5f, SlimeHealth.Fill(5f, 10));
        Assert.Equal(0f, SlimeHealth.Fill(0f, 10));
    }

    [Fact]
    public void EggKindFromSave()
    {
        foreach (var k in new[] { SlimeType.Equipment, SlimeType.Scout })
            Assert.Equal(k, EggKinds.FromSave((int)k));
    }

    [Fact]
    public void BeeLoverPhaseSnapshot()
    {
        Assert.False(BeeTrip.IsAway(BeeTripPhase.Home));
        Assert.True(BeeTrip.CollidersOn(BeeTripPhase.Home));
        Assert.True(BeeTrip.PromptOn(BeeTripPhase.Home));
        Assert.True(BeeTrip.Hidden(BeeTripPhase.Away));
        Assert.False(BeeTrip.CollidersOn(BeeTripPhase.Away));
        Assert.True(BeeTrip.IsAway(BeeTripPhase.Away));
    }

    [Fact]
    public void CaptorSnapshot()
    {
        Assert.False(CaptureRules.ValidCaptorId(""));
        Assert.False(CaptureRules.ValidCaptorId(null));
        // One value carries kind and holder, so a late joiner sees both at once.
        Assert.Equal(HoldKind.Friendly, HoldRules.Decode(HoldRules.Encode(HoldKind.Friendly, "mod.a"), out var id));
        Assert.Equal("mod.a", id);
    }

    [Fact]
    public void GiantSnapshot()
    {
        // A joiner in orbit sees the giant at home: no moon, so the Scout cloud is off.
        var cloud = ScentTrailSync.Cloud(scout: true, giantOnMoon: false, enabled: true, hopper: true);
        Assert.Equal(ScentTrailSync.Cloud(scout: true, giantOnMoon: false, enabled: false, hopper: true), cloud);
    }

    [Fact]
    public void ScanListRoundTrips()
    {
        var kinds = new[] { SlimeType.Medic, SlimeType.Scout };
        Assert.Equal(kinds, SlimeLore.ReadScans(SlimeLore.WriteScans(kinds)));
        Assert.Empty(SlimeLore.ReadScans(""));
        Assert.Empty(SlimeLore.ReadScans("Nonsense,99"));
    }

    private static string? FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "GoodForBusiness.csproj"))) dir = dir.Parent;
        return dir?.FullName;
    }

    private static List<string> ReadNetworkFields(string path)
    {
        using var pe = new PEReader(File.OpenRead(path));
        var md = pe.GetMetadataReader();
        var list = new List<string>();
        foreach (var th in md.TypeDefinitions)
        {
            var td = md.GetTypeDefinition(th);
            foreach (var fh in td.GetFields())
            {
                var f = md.GetFieldDefinition(fh);
                var blob = md.GetBlobBytes(f.Signature);
                // Field signature: 0x06, GENERICINST (0x15), CLASS (0x12), TypeRef/Def token. Match by the type's name.
                if (blob.Length < 4 || blob[0] != 0x06 || blob[1] != 0x15) continue;
                var reader = md.GetBlobReader(f.Signature);
                reader.ReadByte(); reader.ReadByte();
                reader.ReadByte();
                var handle = reader.ReadTypeHandle();
                string name = handle.Kind == HandleKind.TypeReference
                    ? md.GetString(md.GetTypeReference((TypeReferenceHandle)handle).Name)
                    : handle.Kind == HandleKind.TypeDefinition ? md.GetString(md.GetTypeDefinition((TypeDefinitionHandle)handle).Name) : "";
                if (name == "NetworkVariable`1" || name == "NetworkList`1")
                    list.Add(md.GetString(td.Name) + "." + md.GetString(f.Name));
            }
        }
        return list;
    }
}
