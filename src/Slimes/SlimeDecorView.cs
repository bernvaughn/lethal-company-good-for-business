using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Lives on the slime body next to the shapes it wears. It greys them for a dead slime, hides the head shapes from the player who holds
    /// the baby, moves the steam and flashes the beacon. All of it is visual and runs on every peer.
    /// </summary>
    internal sealed class SlimeDecorView : MonoBehaviour
    {
        private struct Piece { public Renderer R; public DecorColor Color; public bool Head; }

        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly List<(Transform T, Vector3 Pos, Vector3 Scale)> _steam = new List<(Transform, Vector3, Vector3)>();
        private Renderer? _beacon;
        private Transform? _pocket;
        private bool _dead, _heldByLocal, _lit;

        /// <summary>Set by the baby slime. True while the host says a monster is drawn. Dead slimes leave it unset.</summary>
        public System.Func<bool>? Distracting;

        internal void Add(Renderer r, DecorColor color, bool head, bool dead)
        {
            _pieces.Add(new Piece { R = r, Color = color, Head = head });
            r.sharedMaterial = DecorBuilder.MaterialFor(color, dead);
        }

        internal void AddSteam(Transform t, Vector3 pos, Vector3 scale) => _steam.Add((t, pos, scale));
        internal bool HasPocket => _pocket != null;
        internal void SetPocket(Transform pocket) => _pocket = pocket;

        public void SetLoaded(bool loaded)
        {
            if (_pocket == null) return;
            var (width, depth, offsetZ) = SlimeDecor.PocketFit(loaded);
            _pocket.localScale = new Vector3(width, 1f, depth);
            _pocket.localPosition = Vector3.forward * offsetZ;
        }

        internal void SetBeacon(Renderer r) => _beacon = r;

        internal void Finish(bool dead)
        {
            _dead = dead;
            enabled = _steam.Count > 0 || _beacon != null;
        }

        /// <summary>A dead slime shows the shapes greyed and the beacon dark.</summary>
        public void SetDead(bool dead)
        {
            if (dead == _dead) return;
            _dead = dead;
            foreach (var p in _pieces) p.R.sharedMaterial = DecorBuilder.MaterialFor(p.Color, dead);
            _lit = false;
        }

        /// <summary>The player who holds the baby sees no hat, antennae or steam, so the view stays clear. Other players still see them.</summary>
        public void SetHeldByLocal(bool held)
        {
            if (held == _heldByLocal) return;
            _heldByLocal = held;
            foreach (var p in _pieces)
                if (p.Head) p.R.enabled = !held;
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("decor");
            try
            {
                if (_dead) return;
                float t = Time.time;
                for (int i = 0; i < _steam.Count; i++)
                {
                    var (rise, scale) = SlimeDecor.SteamPuff(t, i);
                    var s = _steam[i];
                    s.T.localPosition = s.Pos + new Vector3(0f, rise, 0f);
                    s.T.localScale = s.Scale * scale;
                }
                if (_beacon != null)
                {
                    bool lit = SlimeDecor.BeaconLit(t, Distracting != null && Distracting());
                    if (lit != _lit)
                    {
                        _lit = lit;
                        _beacon.sharedMaterial = DecorBuilder.MaterialFor(DecorColor.BeaconCyan, false, lit);
                    }
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeDecorView.Update", faultEx);
            }
        }
    }
}
