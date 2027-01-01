using System;

namespace GoodForBusiness.Logic
{
    /// <summary>What one poll of a Plus table reports. A flag set: a one-shot round can give Start and Result on the same poll.</summary>
    [Flags]
    public enum TableRoundEvents { None = 0, Start = 1, Running = 2, Result = 4 }

    /// <summary>
    /// One Plus table round, as the 0.2 s poll sees it. A multi-step game (HiLo, Mines) shows Active for many polls. Dice, Plinko and Coin Flip
    /// finish inside the start call: the poll never sees Active, only a new RoundId and a BusyUntil time for the roll. Pure.
    /// </summary>
    public sealed class PlusTableRound
    {
        private long _id;
        private bool _active;
        private bool _reported = true;
        private bool _oneShot;
        private bool _known;

        /// <summary>True while a one-shot roll runs (between its start and its BusyUntil).</summary>
        public bool OneShotRunning => _oneShot && !_reported;

        /// <summary>One poll. busyUntil is 0 when the table view does not give it. serverTime is the snapshot's clock.</summary>
        public TableRoundEvents Update(bool first, long roundId, bool active, int stake, double busyUntil, double serverTime)
        {
            if (first || !_known)
            {
                // The first poll, or a table seen for the first time later: its round counts as already known.
                _known = true;
                _id = roundId; _active = active; _reported = true; _oneShot = false;
                return TableRoundEvents.None;
            }
            var ev = TableRoundEvents.None;
            if (active)
            {
                if (!_active || roundId != _id) { _id = roundId; _reported = false; _oneShot = false; ev |= TableRoundEvents.Start; }
                ev |= TableRoundEvents.Running;
                _active = true;
                return ev;
            }
            if (_active && !_reported)
            {
                // A multi-step round ended.
                _active = false; _reported = true;
                return ev | TableRoundEvents.Result;
            }
            _active = false;
            if (roundId != _id && stake > 0)
            {
                // A round that began and ended inside one call: the roll runs until busyUntil.
                _id = roundId; _reported = false; _oneShot = true;
                ev |= TableRoundEvents.Start;
            }
            if (_oneShot && !_reported)
            {
                if (busyUntil > 0 && serverTime < busyUntil) return ev | TableRoundEvents.Running;
                _reported = true;
                return ev | TableRoundEvents.Result;
            }
            return ev;
        }
    }
}
