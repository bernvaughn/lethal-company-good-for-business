using GoodForBusiness.Core;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Cosmetic part of the baby slime. Runs on every peer. It parents to the ship, builds the look,
    /// turns to the nearest player and bobs. It is not an enemy and it has no colliders that block.
    /// </summary>
    public class BabySlime : MonoBehaviour
    {
        private SlimeNetworkSync? _sync;
        private Transform? _body;
        private Vector3 _bodyBase;
        private bool _built;
        private float _phase;

        private void Start()
        {
            _sync = GetComponent<SlimeNetworkSync>();
            _phase = Random.value * 6.28f;
        }

        private void Update()
        {
            if (_sync == null || !_sync.IsSpawned) return;
            var round = StartOfRound.Instance;
            if (round == null) return;

            if (!_built)
            {
                if (_sync.SlimeKind == SlimeType.None) return;
                Build(round);
            }

            // Placement is local to the ship, so it follows the ship in flight.
            transform.localPosition = _sync.ShipLocalPosition.Value;

            var target = NearestPlayerPosition(round);
            if (target.HasValue)
            {
                var flat = target.Value - transform.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f)
                {
                    var want = Quaternion.LookRotation(flat, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, want, 4f * Time.deltaTime);
                }
            }

            if (_body != null)
                _body.localPosition = _bodyBase + new Vector3(0f, 0.02f * Mathf.Abs(Mathf.Sin(Time.time * 1.5f * Mathf.PI + _phase)), 0f);
        }

        private void Build(StartOfRound round)
        {
            if (round.elevatorTransform != null)
                transform.SetParent(round.elevatorTransform, false);
            transform.localPosition = _sync!.ShipLocalPosition.Value;
            transform.localRotation = Quaternion.Euler(0f, _sync.ShipLocalYaw.Value, 0f);
            _body = SlimeVisualFactory.Build(transform, _sync.SlimeKind, BabySlimeRegistration.DonorMaterial).transform;
            _bodyBase = _body.localPosition;
            _built = true;
        }

        private Vector3? NearestPlayerPosition(StartOfRound round)
        {
            Vector3? best = null;
            float bestSq = float.MaxValue;
            var players = round.allPlayerScripts;
            if (players == null) return null;
            foreach (var p in players)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                float d = (p.transform.position - transform.position).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = p.transform.position; }
            }
            return best;
        }
    }
}
