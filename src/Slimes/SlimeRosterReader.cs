using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Bees;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>Builds the roster rows from state that every peer holds, so a client sees what the host sees.</summary>
    internal static class SlimeRosterReader
    {
        public static List<SlimeRow> Read()
        {
            var rows = new List<SlimeRow>();
            var round = StartOfRound.Instance;
            foreach (var sync in SlimeNetworkSync.All)
            {
                try
                {
                    var row = Build(sync, round);
                    if (row != null) rows.Add(row);
                }
                catch (System.Exception e)
                {
                    GoodForBusinessPlugin.Log.LogDebug("[GoodForBusiness] Roster skipped a slime: " + e.Message);
                }
            }
            var order = SlimeKindTable.All.Select((d, i) => (d.Kind, i)).ToDictionary(x => x.Kind, x => x.i);
            return rows.OrderBy(r => order.TryGetValue(r.Kind, out var i) ? i : int.MaxValue).ThenBy(r => r.Grown ? 0 : 1).ToList();
        }

        private static SlimeRow? Build(SlimeNetworkSync sync, StartOfRound? round)
        {
            var kind = sync.SlimeKind;
            if (kind == SlimeType.None) return null;
            var goo = sync.Goo;
            if (goo != null && goo.isEnemyDead) return null;
            var item = sync.GetComponent<BabySlimeItem>();

            var costs = SizeConfig.Costs;
            bool grown = sync.Grown.Value && goo != null;
            var row = new SlimeRow { Kind = kind, Grown = grown, Fed = sync.Fed.Value, MaxStage = SizeStages.MaxStage(costs) };
            if (grown)
            {
                row.Stage = goo!.SizeStage.Value;
                row.TooBig = goo.IsTooBig;
                row.Health = goo.Health.Value;
                row.MaxHealth = goo.MaxHealth.Value;
                row.FedGoal = SizeStages.NextThreshold(row.Stage, sync.Cost.Value, costs);
                row.Place = PlaceOfGrown(sync, goo, round);
            }
            else
            {
                row.FedGoal = System.Math.Max(1, sync.Cost.Value);
                row.Place = PlaceOfBaby(sync, item, round);
            }
            return row;
        }

        internal static SlimePlace PlaceOfGrown(SlimeNetworkSync sync, BusinessGooAI goo, StartOfRound? round)
        {
            var bee = sync.GetComponent<BeeLoverAbility>();
            if (sync.IsCaptured || (bee != null && bee.Away)) return SlimePlace.Away;
            if (goo.InFacility) return SlimePlace.Facility;
            if (round == null) return SlimePlace.Outside;
            if (goo.IsTooBig && goo.OnDeck(round)) return SlimePlace.Deck;
            return ShipClearance.InShip(goo.transform.position) ? SlimePlace.Ship : SlimePlace.Outside;
        }

        internal static SlimePlace PlaceOfBaby(SlimeNetworkSync sync, BabySlimeItem? item, StartOfRound? round)
        {
            if (sync.IsCaptured) return SlimePlace.Away;
            if (item == null) return SlimePlace.Outside;
            var holder = item.isHeld ? item.playerHeldBy : null;
            if (holder != null)
            {
                if (holder.isInsideFactory) return SlimePlace.Facility;
                return holder.isInHangarShipRoom ? SlimePlace.Ship : SlimePlace.Outside;
            }
            if (item.isInFactory) return SlimePlace.Facility;
            return item.isInShipRoom || item.isInElevator ? SlimePlace.Ship : SlimePlace.Outside;
        }
    }
}
