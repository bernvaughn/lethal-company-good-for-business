using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>What a breadcrumb records.</summary>
    public enum CrumbKind { State, JobStart, JobEnd, SuperJump, Spawn, Despawn, Rpc, Fault, Phase }

    /// <summary>One event. It holds no text: the tag is a literal, so recording never allocates.</summary>
    public struct Crumb
    {
        public float Time;
        public int Frame;
        public CrumbKind Kind;
        public ulong Slime;
        public string Tag;
        public int A;
        public int B;
        public float X, Y, Z;
    }

    /// <summary>
    /// A fixed ring of the latest mod events, plus the last few state changes of each slime.
    /// Record copies a struct under a lock and builds no text. Text is built only by Dump.
    /// </summary>
    public sealed class CrumbRing
    {
        public const int Capacity = 256;
        public const int PerSlime = 8;

        private readonly Crumb[] _ring = new Crumb[Capacity];
        private int _next;
        private int _count;
        private readonly Dictionary<ulong, Crumb[]> _slimes = new Dictionary<ulong, Crumb[]>();
        private readonly Dictionary<ulong, int> _slimeNext = new Dictionary<ulong, int>();
        private readonly object _lock = new object();

        public int Count { get { lock (_lock) return _count; } }

        public void Record(float time, int frame, CrumbKind kind, ulong slime, string tag,
            int a = 0, int b = 0, float x = 0f, float y = 0f, float z = 0f)
        {
            var c = new Crumb { Time = time, Frame = frame, Kind = kind, Slime = slime, Tag = tag, A = a, B = b, X = x, Y = y, Z = z };
            lock (_lock)
            {
                _ring[_next] = c;
                _next = (_next + 1) % Capacity;
                if (_count < Capacity) _count++;
                if (slime == 0 || (kind != CrumbKind.State && kind != CrumbKind.JobStart && kind != CrumbKind.JobEnd)) return;
                if (!_slimes.TryGetValue(slime, out var own))
                {
                    own = new Crumb[PerSlime];
                    _slimes[slime] = own;
                    _slimeNext[slime] = 0;
                }
                int n = _slimeNext[slime];
                own[n] = c;
                _slimeNext[slime] = (n + 1) % PerSlime;
            }
        }

        /// <summary>Drops the per-slime history after a despawn. The shared ring keeps its lines.</summary>
        public void Forget(ulong slime)
        {
            lock (_lock)
            {
                _slimes.Remove(slime);
                _slimeNext.Remove(slime);
            }
        }

        public int SlimeCount { get { lock (_lock) return _slimes.Count; } }

        /// <summary>The last transitions of one slime, oldest first. Empty when none.</summary>
        public List<Crumb> ForSlime(ulong slime)
        {
            var list = new List<Crumb>();
            lock (_lock)
            {
                if (!_slimes.TryGetValue(slime, out var own)) return list;
                int start = _slimeNext[slime];
                for (int i = 0; i < PerSlime; i++)
                {
                    var c = own[(start + i) % PerSlime];
                    if (c.Tag != null) list.Add(c);
                }
            }
            return list;
        }

        /// <summary>The shared ring, oldest first.</summary>
        public List<Crumb> Snapshot()
        {
            var list = new List<Crumb>();
            lock (_lock)
            {
                int start = _count < Capacity ? 0 : _next;
                for (int i = 0; i < _count; i++) list.Add(_ring[(start + i) % Capacity]);
            }
            return list;
        }

        /// <summary>Text lines for a log dump, oldest first. The only place that formats.</summary>
        public List<string> Dump(int max = Capacity)
        {
            var all = Snapshot();
            int from = Math.Max(0, all.Count - max);
            var lines = new List<string>(all.Count - from);
            for (int i = from; i < all.Count; i++) lines.Add(Format(all[i]));
            return lines;
        }

        public static string Format(Crumb c)
        {
            var sb = new StringBuilder(80);
            sb.Append(c.Time.ToString("0.00", CultureInfo.InvariantCulture)).Append("s f").Append(c.Frame)
                .Append(' ').Append(c.Kind);
            if (c.Slime != 0) sb.Append(" #").Append(c.Slime);
            sb.Append(' ').Append(c.Tag);
            if (c.Kind == CrumbKind.State || c.Kind == CrumbKind.JobStart || c.Kind == CrumbKind.JobEnd)
                sb.Append(" [").Append(SlimeStateKey.Describe(c.A)).Append(']');
            else if (c.A != 0 || c.B != 0) sb.Append(' ').Append(c.A).Append(',').Append(c.B);
            if (c.X != 0f || c.Y != 0f || c.Z != 0f)
                sb.Append(" @").Append(c.X.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                    .Append(c.Y.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                    .Append(c.Z.ToString("0.0", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }

    /// <summary>The process-wide ring.</summary>
    public static class Crumbs
    {
        public static readonly CrumbRing Ring = new CrumbRing();
    }

    public enum DumpLevel { None, Info, Warn }

    /// <summary>When the crumb dump is written on a scene unload.</summary>
    public static class CrumbDump
    {
        /// <summary>Never for an empty ring. Warn only after a fault since the last dump. Info only with DebugLogging on.</summary>
        public static DumpLevel OnSceneUnload(int faultsSinceDump, int events, bool debugOn)
        {
            if (events <= 0) return DumpLevel.None;
            if (faultsSinceDump > 0) return DumpLevel.Warn;
            return debugOn ? DumpLevel.Info : DumpLevel.None;
        }
    }
}
