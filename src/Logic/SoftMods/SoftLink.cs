using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GoodForBusiness.Logic.SoftMods
{
    public enum LinkState { Unresolved, Absent, Ready, Broken }

    /// <summary>
    /// The one way this mod talks to an optional mod. Absent: the plugin is not loaded, nothing is looked up, one Info line.
    /// Ready: every required type and member was found. Broken: one was not (a changed version) or a call threw; one Warning, then off for good.
    /// </summary>
    public sealed class SoftLink
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private readonly IModEnvironment _env;
        private readonly Action<SoftLogLevel, string> _log;
        private readonly Dictionary<string, Type> _types = new Dictionary<string, Type>();
        private readonly Dictionary<string, MemberInfo> _members = new Dictionary<string, MemberInfo>();

        public ModSpec Spec { get; }
        public LinkState State { get; private set; } = LinkState.Unresolved;
        public string Version { get; private set; } = "";

        public SoftLink(ModSpec spec, IModEnvironment env, Action<SoftLogLevel, string> log)
        {
            Spec = spec;
            _env = env;
            _log = log;
        }

        /// <summary>True when the mod is installed and every required member was found. Resolves on first use.</summary>
        public bool Ready
        {
            get
            {
                if (State == LinkState.Unresolved) Resolve();
                return State == LinkState.Ready;
            }
        }

        /// <summary>Looks the mod up once and logs its one line. Later calls do nothing.</summary>
        public void Resolve()
        {
            if (State != LinkState.Unresolved) return;
            State = LinkState.Absent;
            if (!_env.TryGetPlugin(Spec.Guid, out var version))
            {
                _log(SoftLogLevel.Info, $"{Spec.Name} not installed; {Spec.Feature} off.");
                return;
            }
            Version = version ?? "";
            string? missing = null;
            try { missing = Bind(); }
            catch (Exception e) { missing = e.GetType().Name + ": " + e.Message; }
            if (missing != null)
            {
                State = LinkState.Broken;
                _log(SoftLogLevel.Warning, $"{Spec.Name} {Version}: {missing} not found; {Spec.Feature} off.");
                return;
            }
            State = LinkState.Ready;
            _log(SoftLogLevel.Info, $"{Spec.Feature} on ({Spec.Name} {Version}).");
        }

        /// <summary>The first missing required type or member, or null when all are found.</summary>
        private string? Bind()
        {
            foreach (var ts in Spec.Types)
            {
                var type = _env.FindType(ts.FullName, ts.Assembly);
                if (type == null)
                {
                    if (ts.Optional) { _log(SoftLogLevel.Info, $"{Spec.Name} {Version}: optional type {ts.FullName} not found."); continue; }
                    return ts.FullName;
                }
                _types[ts.FullName] = type;
                foreach (var ms in ts.Members)
                {
                    var found = Find(type, ms);
                    if (found != null) { _members[ts.FullName + "." + ms.Name] = found; continue; }
                    if (ms.Optional) { _log(SoftLogLevel.Info, $"{Spec.Name} {Version}: optional {ts.FullName}.{ms.Name} not found."); continue; }
                    return ts.FullName + "." + ms.Name;
                }
            }
            return null;
        }

        private static MemberInfo? Find(Type type, MemberSpec ms)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                switch (ms.Kind)
                {
                    case MemberKind.Field:
                        { var f = t.GetField(ms.Name, All | BindingFlags.DeclaredOnly); if (f != null) return f; break; }
                    case MemberKind.Property:
                        { var p = t.GetProperty(ms.Name, All | BindingFlags.DeclaredOnly); if (p != null) return p; break; }
                    case MemberKind.FieldOrProperty:
                        {
                            MemberInfo? m = t.GetField(ms.Name, All | BindingFlags.DeclaredOnly);
                            m ??= t.GetProperty(ms.Name, All | BindingFlags.DeclaredOnly);
                            if (m != null) return m;
                            break;
                        }
                    case MemberKind.Method:
                        {
                            var m = t.GetMethods(All | BindingFlags.DeclaredOnly)
                                .FirstOrDefault(x => x.Name == ms.Name && (ms.Param == null || ParamIs(x, ms.Param)));
                            if (m != null) return m;
                            break;
                        }
                    case MemberKind.Constructor:
                        {
                            var c = t.GetConstructors(All | BindingFlags.DeclaredOnly).FirstOrDefault(x => ms.Param == null || ParamIs(x, ms.Param));
                            return c;
                        }
                }
            }
            return null;
        }

        private static bool ParamIs(MethodBase m, string name)
        {
            var ps = m.GetParameters();
            return ps.Length == 1 && ps[0].ParameterType.Name == name;
        }

        /// <summary>The resolved type, or null when the link is not Ready.</summary>
        public Type? TypeOf(string fullName) => Ready && _types.TryGetValue(fullName, out var t) ? t : null;

        /// <summary>The resolved member of a type, or null when the link is not Ready or the member is optional and missing.</summary>
        public MemberInfo? Member(string typeFullName, string name) => Ready && _members.TryGetValue(typeFullName + "." + name, out var m) ? m : null;

        /// <summary>True when the link is Ready and the object is an instance of the type. Never looks at the object's name.</summary>
        public bool IsInstance(string typeFullName, object? o) => o != null && TypeOf(typeFullName) is Type t && t.IsInstanceOfType(o);

        /// <summary>Diagnostics must never turn off a working link or stop the other probes.</summary>
        public void Check(string noun, Func<int> read, Func<string>? detail = null)
        {
            Resolve();
            if (State == LinkState.Absent) return;
            string prefix = $"{Spec.Name} {Version} self-check";
            try
            {
                int count = Ready ? read() : 0;
                string extra = Ready && detail != null ? " " + detail() + "." : "";
                _log(count > 0 ? SoftLogLevel.Info : SoftLogLevel.Warning,
                    $"{prefix} read {count} {noun}." + extra + (count > 0 ? "" : $" Check {Spec.Feature}."));
            }
            catch (Exception e)
            {
                _log(SoftLogLevel.Warning, $"{prefix} read 0 {noun}. {e.GetType().Name}: {e.Message}");
            }
        }

        /// <summary>Turns the link off for good and logs one Warning that names the mod, its version and what failed. Later calls log nothing.</summary>
        public void Fail(string what)
        {
            if (State == LinkState.Broken) return;
            if (State == LinkState.Unresolved) Resolve();
            State = LinkState.Broken;
            _log(SoftLogLevel.Warning, $"{Spec.Name} {Version}: {what}; {Spec.Feature} off.");
        }

        /// <summary>Runs a call into the other mod. The first exception turns the link off with one Warning. After that the body never runs.</summary>
        public T Guard<T>(Func<T> body, T fallback, string what)
        {
            if (!Ready) return fallback;
            try { return body(); }
            catch (Exception e)
            {
                Fail(what + " failed (" + (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message + ")");
                return fallback;
            }
        }
    }
}
