using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One HUD tip.</summary>
    public readonly struct ModTip
    {
        public ModTip(string header, string body, bool warning) { Header = header; Body = body; Warning = warning; }
        public string Header { get; }
        public string Body { get; }
        public bool Warning { get; }
        public bool Same(ModTip o) => Header == o.Header && Body == o.Body && Warning == o.Warning;
    }

    /// <summary>Queue of mod tips. One tip shows per gap, so a tip never replaces another. Pure: no game types.</summary>
    public sealed class TipSchedule
    {
        public const float GapSeconds = 6f;

        private readonly List<ModTip> _pending = new List<ModTip>();
        private float _lastShown;
        private bool _any;

        public int Count => _pending.Count;

        /// <summary>Adds a tip. A tip equal to one still waiting is dropped. Returns whether it was added.</summary>
        public bool Enqueue(ModTip tip)
        {
            foreach (var p in _pending) if (p.Same(tip)) return false;
            _pending.Add(tip);
            return true;
        }

        /// <summary>Takes the first tip when the gap since the last shown tip has passed.</summary>
        public bool TryNext(float now, out ModTip tip)
        {
            tip = default;
            if (_pending.Count == 0) return false;
            if (_any && now - _lastShown < GapSeconds) return false;
            tip = _pending[0];
            _pending.RemoveAt(0);
            _lastShown = now;
            _any = true;
            return true;
        }

        public void Clear() => _pending.Clear();
    }
}
