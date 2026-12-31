using System.Collections.Generic;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>Counts faults per key. The first of a key logs in full. Repeats only count.</summary>
    public sealed class FaultBook
    {
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
        private readonly object _lock = new object();

        public static string Key(string site, string exceptionType, string firstModFrame)
            => site + "|" + exceptionType + "|" + firstModFrame;

        /// <summary>True for the first fault of this key.</summary>
        public bool First(string key)
        {
            lock (_lock)
            {
                _counts.TryGetValue(key, out int n);
                _counts[key] = n + 1;
                return n == 0;
            }
        }

        public int Count(string key) { lock (_lock) return _counts.TryGetValue(key, out int n) ? n : 0; }

        public int Total { get { lock (_lock) { int t = 0; foreach (var v in _counts.Values) t += v; return t; } } }

        public int Kinds { get { lock (_lock) return _counts.Count; } }

        /// <summary>Compact text for the heartbeat: total and the worst few keys. Empty when there are no faults.</summary>
        public string Summary(int top = 3)
        {
            lock (_lock)
            {
                if (_counts.Count == 0) return "";
                var items = new List<KeyValuePair<string, int>>(_counts);
                items.Sort((a, b) => b.Value.CompareTo(a.Value));
                int total = 0;
                foreach (var v in _counts.Values) total += v;
                var sb = new StringBuilder();
                sb.Append(total);
                for (int i = 0; i < items.Count && i < top; i++)
                {
                    int bar = items[i].Key.IndexOf('|');
                    sb.Append(i == 0 ? " (" : ", ").Append(bar > 0 ? items[i].Key.Substring(0, bar) : items[i].Key)
                        .Append(" x").Append(items[i].Value);
                }
                if (items.Count > 0) sb.Append(')');
                return sb.ToString();
            }
        }
    }

    /// <summary>Parks a slime that faults often: 3 faults in 10 s parks it for 30 s, then it retries.</summary>
    public sealed class FaultPark
    {
        public const int Faults = 3;
        public const double WindowSeconds = 10;
        public const double ParkSeconds = 30;

        private sealed class Entry { public double[] Times = new double[Faults]; public int N; public double Until; public bool Announced; }

        private readonly Dictionary<ulong, Entry> _slimes = new Dictionary<ulong, Entry>();

        /// <summary>Records a fault. True when this fault parks the slime.</summary>
        public bool Fault(ulong slime, double now)
        {
            if (!_slimes.TryGetValue(slime, out var e)) { e = new Entry(); _slimes[slime] = e; }
            if (now < e.Until) return false;
            if (e.N == Faults)
            {
                for (int i = 1; i < Faults; i++) e.Times[i - 1] = e.Times[i];
                e.N = Faults - 1;
            }
            e.Times[e.N++] = now;
            if (e.N == Faults && now - e.Times[0] <= WindowSeconds)
            {
                e.Until = now + ParkSeconds;
                e.N = 0;
                e.Announced = false;
                return true;
            }
            return false;
        }

        public bool IsParked(ulong slime, double now) => _slimes.TryGetValue(slime, out var e) && now < e.Until;

        /// <summary>True once when a park has just ended, so the caller logs "resumed" once.</summary>
        public bool TakeResumed(ulong slime, double now)
        {
            if (!_slimes.TryGetValue(slime, out var e) || e.Until <= 0 || now < e.Until || e.Announced) return false;
            e.Announced = true;
            return true;
        }

        public void Forget(ulong slime) => _slimes.Remove(slime);
    }
}
