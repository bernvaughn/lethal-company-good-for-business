using GoodForBusiness.Logic.SoftMods;
using Xunit;

namespace GoodForBusiness.Tests.SoftMods;

public class SoftLinkTests
{
    public static IEnumerable<object[]> Specs() => ModSpecs.All.Select(s => new object[] { s.Guid });
    private static ModSpec Spec(string guid) => ModSpecs.All.Single(s => s.Guid == guid);

    [Theory]
    [InlineData(0, SoftLogLevel.Warning)]
    [InlineData(2, SoftLogLevel.Debug)]
    public void Probe_reports_version_and_count(int count, SoftLogLevel expected)
    {
        var spec = ModSpecs.SellBodies;
        var env = EmitFakes.Installed(spec, "4.5.6");
        env.Link(spec).Check("body items", () => count);
        var line = env.Lines.Last();
        Assert.Equal(expected, line.Level);
        Assert.Contains(spec.Name + " 4.5.6", line.Text);
        Assert.Contains(count + " body items", line.Text);
    }

    [Fact]
    public void A_throwing_probe_warns_and_keeps_the_link_ready()
    {
        var spec = ModSpecs.SellBodies;
        var env = EmitFakes.Installed(spec, "4.5.6");
        var link = env.Link(spec);
        link.Check("bodies", () => throw new InvalidOperationException("no items"));
        Assert.True(link.Ready);
        Assert.Equal(1, env.Warnings);
        Assert.Contains("no items", env.Lines.Last().Text);
    }

    [Fact]
    public void Absent_link_skips_its_probe()
    {
        var env = new FakeEnvironment();
        env.Link(ModSpecs.SellBodies).Check("bodies", () => throw new InvalidOperationException());
        Assert.Equal(0, env.Warnings);
        Assert.Single(env.Lines);
    }

    [Theory, MemberData(nameof(Specs))]
    public void Absent_logs_one_info_line_and_looks_nothing_up(string guid)
    {
        var spec = Spec(guid);
        var env = new FakeEnvironment();
        var link = env.Link(spec);
        Assert.False(link.Ready);
        Assert.False(link.Ready); // a second read adds no line
        Assert.Equal(LinkState.Absent, link.State);
        Assert.Equal(0, env.Warnings);
        Assert.Equal(new[] { $"{spec.Name} not installed; {spec.Feature} off." }, env.Lines.Select(l => l.Text));
        Assert.Empty(env.Lookups);
        Assert.Null(link.TypeOf(spec.Types.FirstOrDefault()?.FullName ?? "x"));
    }

    [Theory, MemberData(nameof(Specs))]
    public void Present_and_complete_is_ready_with_one_info_line(string guid)
    {
        var spec = Spec(guid);
        var env = EmitFakes.Installed(spec, "4.5.6");
        var link = env.Link(spec);
        Assert.True(link.Ready);
        Assert.Equal(0, env.Warnings);
        Assert.Single(env.Lines);
        Assert.Equal(SoftLogLevel.Info, env.Lines[0].Level);
        Assert.Contains("4.5.6", env.Lines[0].Text);
        foreach (var ts in spec.Types) Assert.NotNull(link.TypeOf(ts.FullName));
    }

    public static IEnumerable<object[]> RequiredMembers() =>
        from s in ModSpecs.All
        from t in s.Types
        where !t.Optional
        from m in t.Members
        where !m.Optional
        select new object[] { s.Guid, t.FullName, m.Name };

    public static IEnumerable<object[]> RequiredTypes() =>
        from s in ModSpecs.All from t in s.Types where !t.Optional select new object[] { s.Guid, t.FullName };

    [Theory, MemberData(nameof(RequiredMembers))]
    public void A_missing_required_member_breaks_the_link_with_one_warning(string guid, string type, string member)
    {
        var spec = Spec(guid);
        var env = EmitFakes.Installed(spec, "7.8.9", omitMember: (type, member));
        var link = env.Link(spec);
        Assert.False(link.Ready);
        Assert.False(link.Ready);
        Assert.Equal(LinkState.Broken, link.State);
        var warn = Assert.Single(env.Lines, l => l.Level == SoftLogLevel.Warning);
        Assert.Contains(spec.Name, warn.Text);
        Assert.Contains("7.8.9", warn.Text);
        Assert.Contains(member, warn.Text);
    }

    [Theory, MemberData(nameof(RequiredTypes))]
    public void A_missing_required_type_breaks_the_link_with_one_warning(string guid, string type)
    {
        var spec = Spec(guid);
        var env = EmitFakes.Installed(spec, "7.8.9", omitType: type);
        var link = env.Link(spec);
        Assert.False(link.Ready);
        var warn = Assert.Single(env.Lines, l => l.Level == SoftLogLevel.Warning);
        Assert.Contains(spec.Name, warn.Text);
        Assert.Contains("7.8.9", warn.Text);
        Assert.Contains(type, warn.Text);
    }

    public static IEnumerable<object[]> OptionalMembers() =>
        from s in ModSpecs.All
        from t in s.Types
        where !t.Optional
        from m in t.Members
        where m.Optional
        select new object[] { s.Guid, t.FullName, m.Name };

    [Theory, MemberData(nameof(OptionalMembers))]
    public void A_missing_optional_member_keeps_the_link_ready(string guid, string type, string member)
    {
        var spec = Spec(guid);
        var env = EmitFakes.Installed(spec, omitMember: (type, member));
        var link = env.Link(spec);
        Assert.True(link.Ready);
        Assert.Equal(0, env.Warnings);
        Assert.Contains(env.Lines, l => l.Text.Contains(member));
        Assert.Null(link.Member(type, member));
    }

    [Theory, MemberData(nameof(RequiredMembers))]
    public void With_a_member_gone_the_feature_is_off_and_nothing_runs(string guid, string type, string member)
    {
        var spec = Spec(guid);
        var env = EmitFakes.Installed(spec, "9.9.9", omitMember: (type, member));
        var link = env.Link(spec);
        Assert.False(link.Ready);
        Assert.Equal(LinkState.Broken, link.State);
        Assert.Null(link.TypeOf(type));
        Assert.Null(link.Member(type, member));
        int runs = 0;
        for (int i = 0; i < 50; i++) Assert.Equal(7, link.Guard(() => { runs++; return 1; }, 7, "reading"));
        Assert.Equal(0, runs);
        Assert.Equal(1, env.Warnings);
        Assert.Equal(1, env.Lines.Count);
    }

    [Theory, MemberData(nameof(RequiredTypes))]
    public void With_a_type_gone_the_feature_is_off_and_nothing_runs(string guid, string type)
    {
        var spec = Spec(guid);
        var env = EmitFakes.Installed(spec, "9.9.9", omitType: type);
        var link = env.Link(spec);
        Assert.False(link.Ready);
        Assert.Null(link.TypeOf(type));
        Assert.False(link.Guard(() => true, false, "reading"));
        Assert.Equal(1, env.Warnings);
        Assert.Equal(1, env.Lines.Count);
    }

    [Fact]
    public void Every_mod_names_at_least_one_type_it_reads()
        => Assert.All(ModSpecs.All, s => Assert.NotEmpty(s.Types));

    [Fact]
    public void Interactive_Terminal_API_has_type_and_member_specs()
    {
        var spec = ModSpecs.InteractiveTerminal;
        Assert.All(spec.Types, t => Assert.Equal("InteractiveTerminalAPI", t.Assembly));
        Assert.Contains(spec.Types, t => t.FullName.EndsWith("InteractiveTerminalManager") && t.Members.Any(m => m.Name == "RegisterApplication"));
        Assert.Contains(spec.Types, t => t.FullName.EndsWith("PageApplication`1") && t.Members.Any(m => m.Name == "currentPage"));
    }

    [Fact]
    public void A_call_that_throws_every_frame_logs_one_warning_and_runs_once()
    {
        var spec = ModSpecs.Gorilla;
        var env = EmitFakes.Installed(spec, "1.4.1");
        var link = env.Link(spec);
        int runs = 0;
        for (int i = 0; i < 100; i++)
            Assert.False(link.Guard<bool>(() => { runs++; throw new InvalidCastException("boom"); }, false, "reading anger"));
        Assert.Equal(1, runs);
        var warn = Assert.Single(env.Lines, l => l.Level == SoftLogLevel.Warning);
        Assert.Contains("Lethal Gorilla 1.4.1", warn.Text);
        Assert.Contains("reading anger", warn.Text);
        link.Fail("again");
        Assert.Equal(1, env.Warnings);
    }

    [Fact]
    public void A_full_start_with_no_optional_mod_logs_one_info_line_per_mod_and_nothing_else()
    {
        var env = new FakeEnvironment();
        foreach (var s in ModSpecs.All) env.Link(s).Resolve();
        Assert.Equal(ModSpecs.All.Count, env.Lines.Count);
        Assert.All(env.Lines, l => Assert.Equal(SoftLogLevel.Info, l.Level));
        Assert.Empty(env.Lookups);
    }

    [Fact]
    public void Guids_and_names_are_unique()
    {
        Assert.Equal(ModSpecs.All.Count, ModSpecs.All.Select(s => s.Guid).Distinct().Count());
        Assert.Equal(ModSpecs.All.Count, ModSpecs.All.Select(s => s.Name).Distinct().Count());
    }
}
