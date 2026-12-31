using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// A cheap guard against an effect (sound, particle, face, tip) that starts only under a host check.
    /// A host region is the positive branch of an IsServer or IsHost check, the rest of a method after
    /// "if (!IsServer) return;", the body of a [ServerRpc], and any class named *Host.
    /// A sink call in a host region needs a marker on its line or the line above:
    ///   // client path: Name   (Name is a ClientRpc or a NetworkVariable in src/)
    ///   // host-only effect: reason
    /// A line that calls a ClientRpc or writes a synced .Value is a client path already.
    /// </summary>
    public class HostOnlyEffectsTests
    {
        private static readonly Regex Sink = new Regex(
            @"\b(PlayOneShot|PlayClipAtPoint|DisplayTip|SetFace|GooBurst\.Spawn|SpawnBurst)\s*\(" // sounds, tips, faces, bursts
            + @"|\.Emit\(|\b\w*(particle|Particle|ps|Ps|burst|Burst)\w*\.Play\(" // particles
            + @"|\b\w*([aA]udio|[sS]ource|[sS]fx|[sS]ound)\w*\.Play\(" // AudioSource.Play
            + @"|\b\w*[lL]ight\w*\.(enabled|intensity|range|color)\s*=[^=]" // light writes
            + @"|\bSlimeVisualFactory\.(SetEmotion|SetFace)\s*\(" // class-qualified: the sync has its own SetEmotion
            + @"|\b(?!Show(Tip|Warning)\b)Show[A-Z]\w*\s*\(", RegexOptions.Compiled); // the mod's Show* visual methods
        private static readonly Regex Marker = new Regex(@"//\s*(client path:\s*(\w+)|host-only effect:\s*\S)", RegexOptions.Compiled);
        private static readonly Regex HostIf = new Regex(@"\bif\s*\(\s*(this\.)?(IsServer|IsHost)\b(?!\s*&&\s*!)(?![^)]*\|\|)", RegexOptions.Compiled);
        private static readonly Regex GuardReturn = new Regex(@"\bif\s*\(\s*!\s*(this\.)?(IsServer|IsHost)\b[^;{]*\)\s*(return|\{\s*return)", RegexOptions.Compiled);
        private static readonly Regex ClientPath = new Regex(@"ClientRpc\s*\(|\.Value\s*=[^=]|\bSetEmotionServer\b", RegexOptions.Compiled);

        /// <summary>Returns "line N: text" for each sink in a host region without a client path.</summary>
        internal static List<string> Scan(string source, ISet<string>? clientNames = null)
        {
            var lines = source.Split('\n');
            var found = new List<string>();
            var hostUntil = new Stack<int>(); // brace depth at which each host region ends
            int depth = 0;
            bool pendingBlock = false;      // saw a host if or [ServerRpc]; the next { opens the region
            bool pendingClass = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                string code = raw.Split("//")[0];
                var t = code.Trim();
                if (HostIf.IsMatch(code) || t.StartsWith("[ServerRpc")) pendingBlock = true;
                if (Regex.IsMatch(code, @"\bclass\s+\w+Host\b")) pendingClass = true;
                if (GuardReturn.IsMatch(code) && depth > 0) hostUntil.Push(depth - 1); // to the end of the enclosing block
                bool inHost = hostUntil.Count > 0;
                if (inHost && Sink.IsMatch(code) && !ClientPath.IsMatch(code))
                {
                    string prev = i > 0 ? lines[i - 1] : "";
                    var m = Marker.Match(raw);
                    if (!m.Success) m = Marker.Match(prev);
                    bool ok = m.Success && (m.Groups[2].Length == 0 || clientNames == null || clientNames.Contains(m.Groups[2].Value));
                    if (!ok) found.Add($"line {i + 1}: {t}");
                }
                foreach (char c in code)
                {
                    if (c == '{')
                    {
                        depth++;
                        if (pendingBlock || pendingClass) { hostUntil.Push(depth - 1); pendingBlock = false; pendingClass = false; }
                    }
                    else if (c == '}')
                    {
                        depth--;
                        while (hostUntil.Count > 0 && hostUntil.Peek() >= depth) hostUntil.Pop();
                    }
                }
                // A guarded one-line "if (IsServer) Foo();" has no block: check the same line only.
                if (pendingBlock && !t.EndsWith("{") && t.EndsWith(";"))
                {
                    pendingBlock = false;
                    if (Sink.IsMatch(code) && !ClientPath.IsMatch(code) && !Marker.IsMatch(raw))
                        found.Add($"line {i + 1}: {t}");
                }
            }
            return found;
        }

        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        [Fact]
        public void NoEffectStartsOnlyUnderAHostCheck()
        {
            var files = Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories);
            var bad = new List<string>();
            foreach (var f in files)
                foreach (var hit in Scan(File.ReadAllText(f)))
                    bad.Add($"{Path.GetRelativePath(Root(), f)} {hit}");
            Assert.True(bad.Count == 0,
                "A sound, particle, face or tip starts under a host check. Add a client path or mark it.\n" + string.Join("\n", bad));
        }

        [Fact]
        public void MarkerNamesExistInSource()
        {
            var all = string.Concat(Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
            foreach (Match m in Regex.Matches(all, @"//\s*client path:\s*(\w+)"))
            {
                string name = m.Groups[1].Value;
                Assert.True(Regex.IsMatch(all, @"\b" + name + @"\b[^\n]*(ClientRpc|NetworkVariable)|(ClientRpc\]|NetworkVariable<[^\n]*>)[^\n]*\b" + name + @"\b|\[ClientRpc\][^\n]*\n[^\n]*\b" + name + @"\b"), $"client path '{name}' is not a ClientRpc or NetworkVariable in src/.");
            }
        }

        // ---- Fixture self-tests ----

        [Fact]
        public void Fixture_HostGatedSoundFails()
        {
            var hits = Scan("class A {\n void F() {\n  if (IsServer)\n  {\n   src.PlayOneShot(clip);\n  }\n }\n}");
            Assert.Single(hits);
        }

        [Fact]
        public void Fixture_ReturnGuardMakesTheRestHostOnly()
        {
            var hits = Scan("class A {\n void F() {\n  if (!IsServer) return;\n  src.PlayOneShot(clip);\n }\n void G() { src.PlayOneShot(clip); }\n}");
            Assert.Single(hits);
        }

        [Fact]
        public void Fixture_ClientPathMarkerPasses()
        {
            var hits = Scan("class A {\n void F() {\n  if (IsServer)\n  {\n   src.PlayOneShot(clip); // client path: BoingClientRpc\n  }\n }\n}", new HashSet<string> { "BoingClientRpc" });
            Assert.Empty(hits);
            var unknown = Scan("class A {\n void F() {\n  if (IsServer)\n  {\n   src.PlayOneShot(clip); // client path: Nope\n  }\n }\n}", new HashSet<string> { "BoingClientRpc" });
            Assert.Single(unknown);
        }

        [Fact]
        public void Fixture_ClientRpcCallAndValueWritePass()
        {
            Assert.Empty(Scan("class A {\n void F() {\n  if (IsServer)\n  {\n   BoingClientRpc();\n   Emotion.Value = 2;\n   SetFace(1); Emotion.Value = 3;\n  }\n }\n}"));
        }

        [Theory]
        [InlineData("audio.Play();")]
        [InlineData("_source.Play();")]
        [InlineData("burstParticles.Play();")]
        [InlineData("glowLight.enabled = true;")]
        [InlineData("lantern.light.intensity = 2f;")]
        [InlineData("SlimeVisualFactory.SetEmotion(root, 2);")]
        [InlineData("ShowBeam(target);")]
        public void Fixture_EachSinkTypeFailsUnderAHostCheck(string call)
        {
            Assert.Single(Scan("class A {\n void F() {\n  if (IsServer)\n  {\n   " + call + "\n  }\n }\n}"));
            Assert.Empty(Scan("class A {\n void F() {\n  if (IsServer)\n  {\n   " + call + " // host-only effect: test\n  }\n }\n}"));
            Assert.Empty(Scan("class A {\n void F() {\n  " + call + "\n }\n}"));
        }

        [Fact]
        public void Fixture_ClientCodeIsNotFlagged()
        {
            Assert.Empty(Scan("class A {\n void F() {\n  if (IsServer) { x = 1; }\n  src.PlayOneShot(clip);\n }\n}"));
        }

        [Fact]
        public void Fixture_HostClassIsHostOnly()
        {
            Assert.Single(Scan("class MealHost {\n void F() {\n  src.PlayOneShot(clip);\n }\n}"));
        }
    }
}
