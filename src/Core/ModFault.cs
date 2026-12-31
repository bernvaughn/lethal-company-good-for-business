using System;
using System.Diagnostics;
using System.Text;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using UnityEngine;

namespace GoodForBusiness
{
    /// <summary>
    /// The one place a guarded mod loop, patch or RPC reports an exception. The first fault of a kind logs once
    /// with context and the last crumbs, then flushes the disk log. Repeats only count. Never throws.
    /// </summary>
    internal static class ModFault
    {
        private static readonly FaultBook Book = new FaultBook();
        [ThreadStatic] private static bool _inside;

        private static int _faultsSinceDump;

        /// <summary>Faults reported since the last crumb dump, repeats included.</summary>
        public static int FaultsSinceDump => System.Threading.Volatile.Read(ref _faultsSinceDump);

        public static string Summary() => Book.Summary();

        /// <summary>Reports a fault. True when this is the first of its kind (the full line was logged).</summary>
        public static bool Report(string site, Exception e, BusinessGooAI? slime = null)
        {
            System.Threading.Interlocked.Increment(ref _faultsSinceDump);
            if (_inside) return false;
            _inside = true;
            try
            {
                string frame = FirstModFrame(e.StackTrace);
                string key = FaultBook.Key(site, e.GetType().Name, frame);
                if (slime != null) NoteSlime(slime);
                Crumbs.Ring.Record(Now(), FrameNow(), CrumbKind.Fault, slime != null ? SlimeId(slime) : 0, site);
                if (!Book.First(key)) return false;
                var sb = new StringBuilder(256);
                sb.Append("FAULT in ").Append(site).Append(": ").Append(e.GetType().Name).Append(": ").Append(e.Message);
                sb.Append(" | at ").Append(frame);
                if (slime != null) sb.Append(" | ").Append(SlimeContext(slime));
                ModLog.Error(sb.ToString());
                ModLog.Error("FAULT stack: " + TrimStack(e.StackTrace));
                DumpCrumbs("fault");
                return true;
            }
            catch { return false; }
            finally { _inside = false; }
        }

        /// <summary>Reports a fault for an unhandled exception that Unity logged. The key comes from its stack text.</summary>
        public static void ReportUnity(string message, string stack)
        {
            System.Threading.Interlocked.Increment(ref _faultsSinceDump);
            if (_inside) return;
            _inside = true;
            try
            {
                string frame = FirstModFrame(stack);
                string head = message.Length > 0 ? message.Split('\n')[0] : "";
                int colon = head.IndexOf(':');
                string type = colon > 0 ? head.Substring(0, colon) : head;
                if (!Book.First(FaultBook.Key("unhandled", type, frame))) return;
                Crumbs.Ring.Record(Now(), FrameNow(), CrumbKind.Fault, 0, "unhandled");
                ModLog.Error("FAULT unhandled in mod code: " + head + " | at " + frame);
                ModLog.Error("FAULT stack: " + TrimStack(stack));
                DumpCrumbs("unhandled");
            }
            catch { }
            finally { _inside = false; }
        }

        /// <summary>Writes the ring and each slime's recent changes to the log, then flushes it.</summary>
        public static void DumpCrumbs(string why, bool warn = true)
        {
            System.Threading.Interlocked.Exchange(ref _faultsSinceDump, 0);
            Action<string> write = warn ? (Action<string>)ModLog.Warn : ModLog.Debug;
            try
            {
                var lines = Crumbs.Ring.Dump();
                write($"crumbs ({why}): last {lines.Count} events, oldest first");
                var sb = new StringBuilder(2048);
                foreach (var line in lines)
                {
                    if (sb.Length + line.Length > 3500) { write(sb.ToString().TrimEnd()); sb.Clear(); }
                    sb.Append("  ").Append(line).Append('\n');
                }
                if (sb.Length > 0) write(sb.ToString().TrimEnd());
            }
            catch { }
            ModLog.Flush();
        }

        // Unity's Time class is main thread only. The log hook can run on another thread, so use a clock and a cached frame.
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static volatile int _frame;

        /// <summary>Seconds since the mod loaded. Safe on any thread.</summary>
        public static float Now() => (float)Clock.Elapsed.TotalSeconds;
        public static int FrameNow() => _frame;
        public static void SetFrame(int frame) => _frame = frame;

        /// <summary>Records a crumb for a slime with its current position.</summary>
        public static void Crumb(CrumbKind kind, BusinessGooAI slime, string tag, int a = 0, int b = 0)
        {
            var p = slime.transform.position;
            Crumbs.Ring.Record(Now(), FrameNow(), kind, SlimeId(slime), tag, a, b, p.x, p.y, p.z);
        }

        /// <summary>Records a crumb with no slime.</summary>
        public static void Crumb(CrumbKind kind, string tag, int a = 0, int b = 0)
            => Crumbs.Ring.Record(Now(), FrameNow(), kind, 0, tag, a, b);

        private static ulong SlimeId(BusinessGooAI slime) => slime != null ? slime.NetworkObjectId : 0;

        // Keeps the slime's own state in the ring at the moment of the fault.
        private static void NoteSlime(BusinessGooAI slime)
        {
            Crumb(CrumbKind.State, slime, "at fault", slime.StateKey());
        }

        private static string SlimeContext(BusinessGooAI slime)
        {
            var sb = new StringBuilder(160);
            try
            {
                sb.Append("slime #").Append(SlimeId(slime)).Append(' ').Append(slime.Kind);
                sb.Append(" state [").Append(SlimeStateKey.Describe(slime.StateKey())).Append(']');
                var p = slime.transform.position;
                sb.Append(" pos ").Append(Vec(p));
                var round = StartOfRound.Instance;
                if (round != null && round.elevatorTransform != null)
                    sb.Append(" ship-local ").Append(Vec(round.elevatorTransform.InverseTransformPoint(p)));
            }
            catch (Exception) { sb.Append("(slime context unavailable)"); }
            return sb.ToString();
        }

        private static string Vec(Vector3 v) => $"({v.x:0.0}, {v.y:0.0}, {v.z:0.0})";

        /// <summary>The first stack line that names this mod. Falls back to the first line.</summary>
        internal static string FirstModFrame(string? stack)
        {
            if (string.IsNullOrEmpty(stack)) return "?";
            foreach (var raw in stack!.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Contains("GoodForBusiness.") && !line.Contains("GoodForBusiness.ModFault"))
                {
                    int paren = line.IndexOf('(');
                    return paren > 0 ? line.Substring(0, paren) : line;
                }
            }
            return stack.Split('\n')[0].Trim();
        }

        private static string TrimStack(string? stack)
        {
            if (string.IsNullOrEmpty(stack)) return "?";
            var parts = stack!.Split('\n');
            var sb = new StringBuilder();
            int n = 0;
            foreach (var raw in parts)
            {
                if (n++ >= 8) break;
                if (sb.Length > 0) sb.Append(" <- ");
                var t = raw.Trim();
                int paren = t.IndexOf('(');
                sb.Append(paren > 0 ? t.Substring(0, paren) : t);
            }
            return sb.ToString();
        }
    }

    /// <summary>The always-on cost of the slime loops, in ms. Feeds the heartbeat.</summary>
    internal static class SlimeLoopCost
    {
        private static double _sum, _max, _frameSum;
        private static int _frame = -1, _frames;
        private static long _crumbTicks;

        /// <summary>Adds one loop's ms for this frame.</summary>
        public static void Add(long startTimestamp)
        {
            double ms = (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
            int f = Time.frameCount;
            if (f != _frame)
            {
                CloseFrame();
                _frame = f;
            }
            _frameSum += ms;
        }

        public static void AddCrumbs(long startTimestamp) => _crumbTicks += Stopwatch.GetTimestamp() - startTimestamp;

        private static void CloseFrame()
        {
            if (_frame < 0) return;
            _sum += _frameSum;
            if (_frameSum > _max) _max = _frameSum;
            _frames++;
            _frameSum = 0;
        }

        /// <summary>Average and max ms per frame since the last call, and the crumb ms per frame.</summary>
        public static void TakeWindow(out double avg, out double max, out double crumbs)
        {
            CloseFrame();
            _frame = -1;
            avg = _frames > 0 ? _sum / _frames : 0;
            max = _max;
            crumbs = _frames > 0 ? _crumbTicks * 1000.0 / Stopwatch.Frequency / _frames : 0;
            _sum = _max = 0;
            _frames = 0;
            _crumbTicks = 0;
        }
    }
}
