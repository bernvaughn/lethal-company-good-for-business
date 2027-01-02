namespace GoodForBusiness.Logic
{
    /// <summary>
    /// When the ship keep-clear scan runs. It starts once for each walk map build, then again every <see cref="ScanSeconds"/> after the last
    /// commit. Only the per-frame pump asks; a query only reads <see cref="IsReady"/> and never starts a scan.
    /// </summary>
    public sealed class KeepClearSchedule
    {
        public const float ScanSeconds = 10f;
        private int _committedBuild = -1;
        private float _nextScan;
        private bool _running;

        /// <summary>Scans started, for the benchmark and the log.</summary>
        public int Started { get; private set; }

        /// <summary>True when a committed list exists for this build.</summary>
        public bool IsReady(int build) => _committedBuild == build;

        /// <summary>True (and the scan counts as running) when a scan must start now.</summary>
        public bool TryStart(int build, float now)
        {
            if (_running) return false;
            if (_committedBuild == build && now < _nextScan) return false;
            _running = true;
            Started++;
            return true;
        }

        /// <summary>The scan ended with a committed list for <paramref name="build"/>.</summary>
        public void Commit(int build, float now)
        {
            _running = false;
            _committedBuild = build;
            _nextScan = now + ScanSeconds;
        }

        /// <summary>The scan failed: retry after the normal gap, keep the old list.</summary>
        public void Abort(float now)
        {
            _running = false;
            _nextScan = now + ScanSeconds;
        }

        public bool Running => _running;

        public void Reset() { _committedBuild = -1; _nextScan = 0f; _running = false; }
    }
}
