using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Raises events so that one throwing listener never stops the others.</summary>
    public static class SafeInvoke
    {
        public static void Raise<T1>(Action<T1>? handler, T1 a, Action<Exception>? log)
        {
            if (handler == null) return;
            foreach (var d in handler.GetInvocationList())
            {
                try { ((Action<T1>)d)(a); }
                catch (Exception e) { Report(log, e); }
            }
        }

        public static void Raise<T1, T2>(Action<T1, T2>? handler, T1 a, T2 b, Action<Exception>? log)
        {
            if (handler == null) return;
            foreach (var d in handler.GetInvocationList())
            {
                try { ((Action<T1, T2>)d)(a, b); }
                catch (Exception e) { Report(log, e); }
            }
        }

        public static void Raise<T1, T2, T3>(Action<T1, T2, T3>? handler, T1 a, T2 b, T3 c, Action<Exception>? log)
        {
            if (handler == null) return;
            foreach (var d in handler.GetInvocationList())
            {
                try { ((Action<T1, T2, T3>)d)(a, b, c); }
                catch (Exception e) { Report(log, e); }
            }
        }

        private static void Report(Action<Exception>? log, Exception e)
        {
            try { log?.Invoke(e); } catch { /* the logger must not throw either */ }
        }
    }

    /// <summary>A list of test functions that other mods add. A test that throws counts as false.</summary>
    public class TestList<T>
    {
        private readonly List<Func<T, bool>> _tests = new List<Func<T, bool>>();

        public int Count { get { lock (_tests) return _tests.Count; } }

        public bool Add(Func<T, bool>? test)
        {
            if (test == null) return false;
            lock (_tests)
            {
                if (_tests.Contains(test)) return false;
                _tests.Add(test);
                return true;
            }
        }

        public bool Remove(Func<T, bool>? test)
        {
            if (test == null) return false;
            lock (_tests) return _tests.Remove(test);
        }

        public bool AnyTrue(T arg, Action<Exception>? log)
        {
            Func<T, bool>[] copy;
            lock (_tests) copy = _tests.ToArray();
            foreach (var t in copy)
            {
                try { if (t(arg)) return true; }
                catch (Exception e)
                {
                    try { log?.Invoke(e); } catch { }
                }
            }
            return false;
        }
    }
}
