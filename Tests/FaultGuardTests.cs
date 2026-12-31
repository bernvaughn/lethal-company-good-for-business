using System.Text.RegularExpressions;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>
    /// Every Harmony prefix, postfix and finalizer, every RPC handler and every Update, LateUpdate, FixedUpdate and
    /// DoAIInterval in src/ must catch and report to ModFault. A fault then logs once with context and does not repeat
    /// every frame. Transpilers run once at patch time and are not covered.
    /// </summary>
    public class FaultGuardTests
    {
        private const string Mods = @"(?:(?:public|private|protected|internal|static|override|virtual|unsafe)\s+)*";
        private const string Sig = @"(?<mods>" + Mods + @")(?<ret>[\w<>\[\],.?]+)\s+(?<name>\w+)\s*\((?<args>[^)]*)\)\s*";
        private static readonly Regex Attr = new Regex(@"\[(?:HarmonyPrefix|HarmonyPostfix|HarmonyFinalizer|ServerRpc|ClientRpc|Rpc)\b[^\]]*\]");
        private static readonly Regex Named = new Regex(
            @"(?<mods>" + Mods + @")(?<ret>[\w<>\[\],.?]+)\s+(?<name>(?:Prefix|Postfix|Finalizer)\w*|Update|LateUpdate|FixedUpdate|DoAIInterval)\s*\((?<args>[^)]*)\)\s*(?=\{|=>)");
        private static readonly Regex AfterAttr = new Regex(@"\s*\[");

        public record Method(string Name, int Line, string? Body);

        /// <summary>The guarded methods in a source text. Body is null for an expression body or one without braces.</summary>
        public static List<Method> Find(string source)
        {
            var found = new Dictionary<int, Match>();
            foreach (Match a in Attr.Matches(source))
            {
                int i = SkipAttributes(source, a.Index + a.Length);
                var sm = Regex.Match(source.Substring(i), @"^\s*" + Sig);
                if (sm.Success)
                {
                    var m = new Regex(Sig).Match(source, i + (sm.Length - sm.Value.TrimStart().Length));
                    found[m.Groups["name"].Index] = m;
                }
            }
            foreach (Match m in Named.Matches(source))
            {
                string n = m.Groups["name"].Value;
                bool loop = n is "Update" or "LateUpdate" or "FixedUpdate" or "DoAIInterval";
                if (loop && m.Groups["args"].Value.Trim().Length > 0) continue;
                if (!loop && !m.Groups["mods"].Value.Contains("static")) continue;
                found[m.Groups["name"].Index] = m;
            }
            var list = new List<Method>();
            foreach (var m in found.Values.OrderBy(x => x.Index))
            {
                int line = 1 + source.Take(m.Index).Count(c => c == '\n');
                int after = m.Index + m.Length;
                string? body = after < source.Length && source[after] == '{' ? Block(source, after) : null;
                list.Add(new Method(m.Groups["name"].Value, line, body));
            }
            return list;
        }

        private static int SkipAttributes(string s, int i)
        {
            while (true)
            {
                var m = AfterAttr.Match(s, i);
                if (!m.Success || m.Index != i) return i;
                int depth = 0, j = i + m.Length - 1;
                for (; j < s.Length; j++)
                {
                    if (s[j] == '[') depth++;
                    else if (s[j] == ']' && --depth == 0) break;
                }
                i = j + 1;
            }
        }

        private static string Block(string s, int open)
        {
            int depth = 0;
            for (int i = open; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"')
                {
                    for (i++; i < s.Length && s[i] != '"'; i++) if (s[i] == '\\') i++;
                }
                else if (c == '\'')
                {
                    for (i++; i < s.Length && s[i] != '\''; i++) if (s[i] == '\\') i++;
                }
                else if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') i = s.IndexOf('\n', i) is var n and >= 0 ? n : s.Length;
                else if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return s.Substring(open, i - open + 1);
            }
            return s.Substring(open);
        }

        public static bool Guarded(string? body)
            => body != null && body.Contains("catch") && (body.Contains("ModFault.") || body.Contains("FaultRecover("));

        [Fact]
        public void EveryPatchRpcAndLoopReportsToModFault()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "GoodForBusiness.csproj")))
                root = root.Parent;
            Assert.NotNull(root);
            var src = Path.Combine(root!.FullName, "src");
            var missing = new List<string>();
            int total = 0;
            foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                foreach (var m in Find(File.ReadAllText(file)))
                {
                    total++;
                    if (!Guarded(m.Body)) missing.Add($"{Path.GetRelativePath(src, file)}:{m.Line} {m.Name}");
                }
            }
            Assert.True(total > 100, "The scan found only " + total + " methods. The matcher is broken.");
            Assert.True(missing.Count == 0, "Unguarded:" + Environment.NewLine + string.Join(Environment.NewLine, missing));
        }

        [Fact]
        public void FindsAttributePatchWithPriorityAttribute()
        {
            var found = Find("[HarmonyPrefix]\n [HarmonyPriority(Priority.First)]\n private static bool Run(int x)\n { return true; }");
            Assert.Single(found);
            Assert.Equal("Run", found[0].Name);
            Assert.False(Guarded(found[0].Body));
        }

        [Fact]
        public void FindsRpcAndLoopsAndNamedPatches()
        {
            var found = Find("[ClientRpc] private void HopClientRpc(int a) { try { } catch (Exception e) { ModFault.Report(\"x\", e); } }\n"
                + "void Update() { }\n public override void DoAIInterval() { }\n static void Postfix() { }\n void Update(int x) { }");
            Assert.Equal(new[] { "HopClientRpc", "Update", "DoAIInterval", "Postfix" }, found.Select(f => f.Name).ToArray());
            Assert.True(Guarded(found[0].Body));
            Assert.False(Guarded(found[1].Body));
        }

        [Fact]
        public void ExpressionBodyAndMissingModFaultAreNotGuarded()
        {
            var found = Find("[HarmonyPostfix] static void Go() => Run();");
            Assert.Single(found);
            Assert.False(Guarded(found[0].Body));
            Assert.False(Guarded("{ try { } catch { } }"));
            Assert.True(Guarded("{ try { } catch (System.Exception e) { FaultRecover(\"s\", e); } }"));
        }

        [Fact]
        public void BraceCountSkipsStringsAndComments()
        {
            var found = Find("static void Prefix() { var s = \"}\"; // }\n try { } catch (Exception e) { ModFault.Report(\"a\", e); } }\n class X { }");
            Assert.True(Guarded(found[0].Body));
        }
    }
}
