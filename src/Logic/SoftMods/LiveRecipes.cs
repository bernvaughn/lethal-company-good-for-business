using System;
using System.Collections;
using System.Collections.Generic;

namespace GoodForBusiness.Logic.SoftMods
{
    /// <summary>An empty station is still loading. Only an unreadable station enables random dishes.</summary>
    public sealed class LiveRecipes
    {
        private readonly Func<IEnumerable?> _read;
        private readonly Func<IEnumerable, IReadOnlyList<RecipeDef>> _decode;
        private readonly Action<SoftLogLevel, string> _log;
        private IReadOnlyList<RecipeDef>? _recipes;
        private bool _attempted;
        private bool _waiting;

        public LiveRecipes(Func<IEnumerable?> read, Func<IEnumerable, IReadOnlyList<RecipeDef>> decode,
            Action<SoftLogLevel, string> log)
        {
            _read = read;
            _decode = decode;
            _log = log;
        }

        public bool UseFallback { get; private set; }

        public void NewLanding()
        {
            if (_waiting) _attempted = false;
        }

        public void Reset()
        {
            _recipes = null;
            _attempted = false;
            UseFallback = false;
        }

        public IReadOnlyList<RecipeDef>? Get()
        {
            if (_attempted) return _recipes;
            _attempted = true;
            string held = "no readable value";
            try
            {
                var raw = _read();
                held = raw == null ? "null" : raw.GetType().ToString();
                if (raw is ICollection list) held += $" (count {list.Count})";
                if (raw != null) _recipes = _decode(raw);
            }
            catch (Exception e)
            {
                Fail(held + ", " + e.GetType().Name + ": " + e.Message);
                return null;
            }

            if (_recipes == null) Fail(held);
            else if (_recipes.Count == 0)
            {
                if (!_waiting) _log(SoftLogLevel.Warning, $"held {held}, 0 recipes. Will retry on the next landing.");
                _waiting = true;
            }
            else if (_waiting)
            {
                _waiting = false;
                _log(SoftLogLevel.Info, $"recovered with {_recipes.Count} recipes.");
            }
            return _recipes;
        }

        private void Fail(string held)
        {
            UseFallback = true;
            _waiting = false;
            _log(SoftLogLevel.Warning, $"held {held}. Recipes cannot be read, so any 3 ingredients make a random dish.");
        }
    }
}
