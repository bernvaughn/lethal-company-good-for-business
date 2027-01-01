using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Why a rider leaves its stack.</summary>
    public enum StackLeave
    {
        None, Job, Scared, Hurt, Monster, Recall, Fed, BaseLeft, BaseDied, BaseJob, BaseMoved, GiantBusy, Held, BiggerBase,
        ShipTakeoff, BadPlace,
        NoHeadroom, Grew, Landing, KeepClear,
        RoundEnd, Despawned, HoldLost,
    }

    /// <summary>Where a stack stands. A ship stack is inside the ship and keeps a ship-local spot.</summary>
    public enum StackPlace { Surface, Ship }

    /// <summary>What the host knows about one slime when it asks about stacking. No game types.</summary>
    public struct StackFacts
    {
        public bool InRoom;
        public bool Grown, TooBig, Dead, HasJob, MonsterNear, InFacility, Aboard, InHull, ShipLanded, Recall;
        public bool Resting, Hopping, Floating, InChain, Launching, Held, Scared, HurtRecent, Fed;
        /// <summary>Only an invite reads these (<see cref="StackRules.MayBeInvited"/>): a slime busy in a way the rider's own idle try never meets.</summary>
        public bool Dancing, Fleeing, SuperJump, Riding, HasRiders, CooldownOver;
        /// <summary>Dome height in metres, no hat. Larger sits lower in the stack.</summary>
        public float Size;
        public ulong Id;
    }

    /// <summary>A rider as the order sees it: dome height, height of its seat top above its own feet, and id.</summary>
    public readonly struct StackSlot
    {
        public readonly float Size;
        public readonly float SeatTop;
        public readonly ulong Id;
        public StackSlot(float size, ulong id) { Size = size; SeatTop = size; Id = id; }
        public StackSlot(float size, float seatTop, ulong id) { Size = size; SeatTop = seatTop; Id = id; }
    }

    /// <summary>A possible base: its facts, its riders now, and its distance to the slime that looks for one.</summary>
    public readonly struct StackCandidate
    {
        public readonly StackFacts Facts;
        public readonly int Riders;
        public readonly float Distance;
        public StackCandidate(in StackFacts facts, int riders, float distance) { Facts = facts; Riders = riders; Distance = distance; }
    }

    /// <summary>
    /// Pure rules for the idle slime stack: who may ride, who may be the base, the order, when a rider must hop off,
    /// and the small happy arcs. No game types. Largest slime at the bottom. The room above decides how tall a stack gets;
    /// a safety cap of 8 riders on a giant and 5 on a grown base stops the rest.
    /// </summary>
    public static class StackRules
    {
        /// <summary>Safety cap: most riders on a grown base (looks, netcode, cost). The room above decides first.</summary>
        public const int MaxGrownRiders = 5;
        /// <summary>Safety cap: most riders on a giant base.</summary>
        public const int MaxGiantRiders = 8;
        /// <summary>Tallest column including the base. It sizes the client seat table.</summary>
        public const int MaxStack = MaxGiantRiders + 1;
        /// <summary>Metres one slot of a capped stack may need, for the length of the surface cast.</summary>
        public const float CastPerSlot = 2f;
        /// <summary>Length of the surface cast up: the tallest capped stack plus the ceiling gap.</summary>
        public const float SurfaceCastMeters = MaxStack * CastPerSlot + CeilingGap;
        /// <summary>A hop-off spot keeps this far from a living player, in metres.</summary>
        public const float PlayerClearance = 1.0f;
        public const float JoinReach = 6f;
        public const float HopMin = 6f, HopMax = 15f;
        public const float WakeSeconds = 0.5f;
        public const float RetryMin = 4f, RetryMax = 8f;
        public const float LeaveCooldown = 20f;
        public const float LeaseMin = 45f, LeaseMax = 90f;
        /// <summary>A rider sits this share of its own body height down into the goo of the one below.</summary>
        public const float Sink = 0.12f;
        public const float HopHeight = 0.35f, HopSeconds = 0.5f;
        public const float JoinSeconds = 0.45f, JoinHeight = 0.6f;
        public const float SwayMeters = 0.04f;
        public const float MovedMeters = 0.35f;
        /// <summary>Reach of a join inside the ship, in metres. The deck is small.</summary>
        public const float ShipJoinReach = 4f;
        /// <summary>Gap kept between the top of a ship stack and the ceiling, lamps or monitor wall.</summary>
        public const float CeilingGap = 0.15f;
        /// <summary>A hat or stem above the dome, as a share of the body height of the top rider (the Medic stem is 1.42 against a 1.0 dome).</summary>
        public const float HatAllowance = 0.45f;
        /// <summary>No headroom known: the open sky of the surface.</summary>
        public const float OpenRoom = 99f;

        /// <summary>
        /// True when a slime stands in the ship room. With a ready walk map the slime must be on a ship floor node inside the ship.
        /// With no map (take-off, descent, build in progress) the room bounds decide, so a stack that stands stays.
        /// </summary>
        public static bool InShipRoom(bool tooBig, bool inFacilityOrAway, bool mapReady, bool onShipFloorNode, bool inShip, bool inRoomBounds)
        {
            if (tooBig || inFacilityOrAway) return false;
            return mapReady ? onShipFloorNode && inShip : inRoomBounds;
        }

        /// <summary>A slime that is due to nap first tries one join: grown, in the room, no riders, no cooldown.</summary>
        public static bool JoinBeforeNap(bool inRoom, bool tooBig, bool hasRiders, bool cooldownOver) => inRoom && !tooBig && !hasRiders && cooldownOver;

        private static bool Idle(in StackFacts f) =>
            !f.Dead && !f.HasJob && !f.MonsterNear && !f.InFacility && !f.Aboard && !f.InHull && f.ShipLanded && !f.Recall
            && f.Resting && !f.Hopping && !f.Floating && !f.InChain && !f.Launching && !f.Held && !f.Scared && !f.HurtRecent && !f.Fed;

        /// <summary>A grown slime that is not too big, idle on the surface.</summary>
        public static bool MayRide(in StackFacts f) => f.Grown && !f.TooBig && Idle(f);

        /// <summary>
        /// A slime inside the ship on a deck floor, at rest. It ignores the landing state: a ship stack stays through take-off, orbit and landing.
        /// A too-big slime is never inside the ship, so it never stacks there.
        /// </summary>
        private static bool IdleShip(in StackFacts f) =>
            !f.Dead && !f.HasJob && !f.MonsterNear && !f.InFacility && f.InRoom && !f.TooBig
            && f.Resting && !f.Hopping && !f.Floating && !f.InChain && !f.Launching && !f.Held && !f.Scared && !f.HurtRecent && !f.Fed;

        public static bool MayRide(in StackFacts f, StackPlace place) => place == StackPlace.Ship ? f.Grown && IdleShip(f) : MayRide(f);

        public static bool MayBeBase(in StackFacts f, int riders, StackPlace place) =>
            place == StackPlace.Ship ? f.Grown && IdleShip(f) && riders < RiderCap(false) : MayBeBase(f, riders);

        /// <summary>The safety cap of riders for a base of this size.</summary>
        public static int RiderCap(bool tooBig) => tooBig ? MaxGiantRiders : MaxGrownRiders;

        /// <summary>Free metres above the base feet under open air or a roof. No hit: open sky.</summary>
        public static float SurfaceHeadroom(bool hit, float hitY, float footY) => hit ? Math.Max(0f, hitY - footY) : OpenRoom;

        /// <summary>Rider indexes in leave order: the top rider first, the lowest last.</summary>
        public static int[] LeaveOrder(int count)
        {
            var o = new int[Math.Max(0, count)];
            for (int i = 0; i < o.Length; i++) o[i] = o.Length - 1 - i;
            return o;
        }

        /// <summary>A landing spot is clear of players when the nearest living one is at least <see cref="PlayerClearance"/> away.</summary>
        public static bool LandingClearOfPlayers(float nearestPlayerMeters) => nearestPlayerMeters >= PlayerClearance;

        /// <summary>An idle grown or too-big slime on the surface may carry riders. A giant at the deck or in the hull never does.</summary>
        public static bool MayBeBase(in StackFacts f, int riders)
        {
            if (!f.Grown || !Idle(f)) return false;
            return riders < RiderCap(f.TooBig);
        }

        /// <summary>
        /// The base this slime joins: in reach, with room, at least as large. A giant wins over a grown base, then the larger, then the nearer.
        /// Equal size: the lower id is the base. Returns -1 for none.
        /// </summary>
        public static int PickBase(in StackFacts self, IReadOnlyList<StackCandidate> candidates) => PickBase(self, candidates, StackPlace.Surface);

        public static int PickBase(in StackFacts self, IReadOnlyList<StackCandidate> candidates, StackPlace place)
        {
            if (!MayRide(self, place)) return -1;
            float reach = place == StackPlace.Ship ? ShipJoinReach : JoinReach;
            int best = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c.Facts.Id == self.Id || c.Distance > reach || !MayBeBase(c.Facts, c.Riders, place)) continue;
                if (!c.Facts.TooBig && !Larger(c.Facts, self)) continue;
                if (best < 0 || Better(c, candidates[best])) best = i;
            }
            return best;
        }

        // ---- The invite: a napping host asks a neighbour onto its head ----

        /// <summary>Why a napping host did not seat a guest. The counts go in the debug log.</summary>
        public enum InviteRefusal { None, HostNotBase, HostBlocked, Busy, Larger, Full, Far, OtherFloor, TooLow, Monster, HoldRefused }

        /// <summary>Invites the host sends per frame for the whole herd.</summary>
        public const int InvitesPerFrame = 2;
        /// <summary>Guests one invite tries before it gives up until the next retry.</summary>
        public const int InviteTries = 3;
        public const float InviteRetryMin = 15f, InviteRetryMax = 30f;

        /// <summary>Seconds until a napping host invites again. <paramref name="roll"/> is 0 to 1.</summary>
        public static float NextInvite(float roll) => InviteRetryMin + Clamp01(roll) * (InviteRetryMax - InviteRetryMin);

        /// <summary>
        /// A slime the invite may lift onto a head. The caller sets Resting for a resting or napping slime. Everything that keeps a slime off
        /// a stack keeps it from being invited, and so do a dance, a flight, a super jump, a seat already taken and riders of its own.
        /// </summary>
        public static bool MayBeInvited(in StackFacts guest, StackPlace place) =>
            MayRide(guest, place) && !guest.Dancing && !guest.Fleeing && !guest.SuperJump && !guest.Riding && !guest.HasRiders && guest.CooldownOver;

        /// <summary>
        /// The refusal of one host and guest pair from their facts alone, or None. The host's Resting fact is set by the caller (napping counts).
        /// Size order: the host must be larger than the guest (a giant on the surface takes any size). Monsters and the ship fit are the caller's.
        /// </summary>
        public static InviteRefusal InviteCheck(in StackFacts host, int hostRiders, in StackFacts guest, float distance, bool otherFloor, StackPlace place)
        {
            if (!MayBeBase(host, 0, place)) return InviteRefusal.HostNotBase;
            if (!MayBeInvited(guest, place)) return InviteRefusal.Busy;
            if (!host.TooBig && !Larger(host, guest)) return InviteRefusal.Larger;
            if (!MayBeBase(host, hostRiders, place)) return InviteRefusal.Full;
            if (otherFloor) return InviteRefusal.OtherFloor;
            if (distance > (place == StackPlace.Ship ? ShipJoinReach : JoinReach)) return InviteRefusal.Far;
            return InviteRefusal.None;
        }

        private static bool Larger(in StackFacts a, in StackFacts b) => a.Size > b.Size || (a.Size == b.Size && a.Id < b.Id);

        private static bool Better(in StackCandidate a, in StackCandidate b)
        {
            if (a.Facts.TooBig != b.Facts.TooBig) return a.Facts.TooBig;
            if (a.Riders != b.Riders) return a.Riders > b.Riders; // join the bigger stack
            return a.Distance < b.Distance;
        }

        /// <summary>The index (0 = lowest rider) where a newcomer goes, largest at the bottom. Equal size: the lower id goes lower.</summary>
        public static int SeatFor(float size, ulong id, IReadOnlyList<StackSlot> riders)
        {
            int at = 0;
            while (at < riders.Count && (riders[at].Size > size || (riders[at].Size == size && riders[at].Id < id))) at++;
            return at;
        }

        /// <summary>The stack with the newcomer in place by size. The slot list is rider order, lowest first.</summary>
        public static List<StackSlot> Insert(IReadOnlyList<StackSlot> riders, StackSlot newcomer)
        {
            var list = new List<StackSlot>(riders);
            list.Insert(SeatFor(newcomer.Size, newcomer.Id, riders), newcomer);
            return list;
        }

        /// <summary>Height of the seat top above the feet: the top of the body dome (never the hat) at draw scale, squashed by the live pose height.</summary>
        public static float SeatTop(float drawScale, float poseY) => FeedBox.BodyHeight(drawScale) * poseY;

        /// <summary>Seat of a rider on a seat top: sunk a little into the goo.</summary>
        public static float SeatStep(float belowSeatTop, float riderBodyHeight) => belowSeatTop - Sink * riderBodyHeight;

        /// <summary>
        /// Height of each seat above the base feet, lowest first. <paramref name="baseSeatTop"/> is the seat top of the base.
        /// Each rider sits on the seat top of the one below, sunk by <see cref="Sink"/> of its own body height. One column.
        /// </summary>
        public static float[] SeatHeights(float baseSeatTop, IReadOnlyList<StackSlot> riders)
        {
            var y = new float[riders.Count];
            for (int i = 0; i < riders.Count; i++)
                y[i] = i == 0 ? SeatStep(baseSeatTop, riders[0].Size) : y[i - 1] + riders[i - 1].SeatTop - Sink * riders[i].Size;
            return y;
        }

        /// <summary>The debug line for a stack that formed or changed.</summary>
        public static string SeatLine(string baseKind, int sizeStage, bool tooBig, bool napping, float bodyTop, float seatTop, IReadOnlyList<float> seats)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            sb.Append("Slime stack seats: ").Append(baseKind).Append(" base, size stage ").Append(sizeStage.ToString(ci))
              .Append(tooBig ? " (too big)" : " (grown)").Append(napping ? ", napping" : ", awake")
              .Append(", body top ").Append(bodyTop.ToString("0.00", ci)).Append(" m, seat top ").Append(seatTop.ToString("0.00", ci)).Append(" m, seats");
            for (int i = 0; i < seats.Count; i++) sb.Append(i == 0 ? " " : ", ").Append(seats[i].ToString("0.00", ci));
            sb.Append(" m.");
            return sb.ToString();
        }

        /// <summary>
        /// Why a rider must hop off now, or None. The first matching reason wins. <paramref name="baseGone"/> is a base that left, despawned or lost its seat.
        /// <paramref name="baseMoved"/> is a base that moved off its spot.
        /// </summary>
        public static StackLeave BreakReason(in StackFacts rider, in StackFacts baseFacts, bool baseGone, bool baseMoved) =>
            BreakReason(rider, baseFacts, baseGone, baseMoved, StackPlace.Surface);

        /// <summary>At round end a ship stack keeps its seat (it rides the ship home); a surface stack leaves with a line.</summary>
        public static bool RoundEndKeeps(StackPlace place) => place == StackPlace.Ship;

        /// <summary>On the ship, take-off, recall and the landing state never break a stack. The rider must be in the room and at rest.</summary>
        public static StackLeave BreakReason(in StackFacts rider, in StackFacts baseFacts, bool baseGone, bool baseMoved, StackPlace place)
        {
            if (place == StackPlace.Ship) return ShipBreakReason(rider, baseFacts, baseGone, baseMoved);
            if (rider.Held) return StackLeave.Held;
            if (rider.Recall) return StackLeave.Recall;
            if (!rider.ShipLanded) return StackLeave.ShipTakeoff;
            if (rider.Dead) return StackLeave.Held;
            if (rider.Scared) return StackLeave.Scared;
            if (rider.HurtRecent) return StackLeave.Hurt;
            if (rider.Fed) return StackLeave.Fed;
            if (rider.MonsterNear) return StackLeave.Monster;
            if (rider.HasJob) return StackLeave.Job;
            if (rider.Aboard || rider.InHull || rider.InFacility) return StackLeave.BadPlace;
            if (baseFacts.Dead) return StackLeave.BaseDied;
            if (baseGone) return StackLeave.BaseLeft;
            if (baseFacts.HasJob) return StackLeave.BaseJob;
            if (baseFacts.TooBig && (baseFacts.Hopping || baseFacts.Launching || baseFacts.Floating || baseFacts.InChain
                || baseFacts.Scared || baseFacts.HurtRecent || baseFacts.MonsterNear || baseFacts.Held)) return StackLeave.GiantBusy;
            if (baseMoved || baseFacts.Hopping || baseFacts.Launching || baseFacts.Floating || baseFacts.InChain || baseFacts.Held) return StackLeave.BaseMoved;
            if (baseFacts.Aboard || baseFacts.InHull || baseFacts.InFacility || baseFacts.Recall) return StackLeave.BaseMoved;
            return StackLeave.None;
        }

        private static StackLeave ShipBreakReason(in StackFacts rider, in StackFacts baseFacts, bool baseGone, bool baseMoved)
        {
            if (rider.Held) return StackLeave.Held;
            if (rider.Dead) return StackLeave.Held;
            if (rider.Scared) return StackLeave.Scared;
            if (rider.HurtRecent) return StackLeave.Hurt;
            if (rider.MonsterNear) return StackLeave.Monster;
            if (rider.HasJob) return StackLeave.Job;
            if (rider.InFacility || !rider.InRoom) return StackLeave.BadPlace;
            if (rider.TooBig) return StackLeave.Grew;
            if (baseFacts.Dead) return StackLeave.BaseDied;
            if (baseGone) return StackLeave.BaseLeft;
            if (baseFacts.HasJob) return StackLeave.BaseJob;
            if (baseFacts.TooBig) return StackLeave.Grew;
            if (baseMoved || baseFacts.Hopping || baseFacts.Launching || baseFacts.Floating || baseFacts.InChain || baseFacts.Held) return StackLeave.BaseMoved;
            if (baseFacts.InFacility || !baseFacts.InRoom) return StackLeave.BaseMoved;
            return StackLeave.None;
        }

        // ---- Height: a ship stack fits under the ceiling ----

        /// <summary>
        /// Height of the top of a ship stack above the floor: the top seat plus the body of the top rider plus a hat allowance.
        /// <paramref name="seats"/> are the seat heights above the base feet, lowest first. With no rider it is the base seat top plus its own hat allowance.
        /// </summary>
        public static float StackTop(float baseSeatTop, IReadOnlyList<float> seats, float topBodyHeight)
        {
            float bottom = seats.Count == 0 ? baseSeatTop - topBodyHeight : seats[seats.Count - 1];
            return bottom + topBodyHeight * (1f + HatAllowance);
        }

        /// <summary>True when the top leaves the ceiling gap under the measured headroom.</summary>
        public static bool FitsUnder(float headroom, float top) => top + CeilingGap <= headroom;

        /// <summary>Free metres above the top that a hop may use. Never negative, never above <paramref name="max"/>.</summary>
        public static float HopRoom(float headroom, float top, float max)
        {
            float room = headroom - top - CeilingGap;
            return room < 0f ? 0f : room > max ? max : room;
        }

        /// <summary>The hop a rider may make with this much free room: none under 5 cm, else the lesser of the hop and the room.</summary>
        public static float LimitedHop(float room, float hop) => room < 0.05f ? 0f : Math.Min(hop, room);

        /// <summary>At touchdown a ship rider of a kind that pops out leaves its stack; a kind that stays aboard keeps it.</summary>
        public static bool LeavesAtLanding(bool staysAboard) => !staysAboard;

        /// <summary>The debug line for a ship stack. Place is ship-local.</summary>
        public static string FormLine(string verb, string rider, string baseKind, int up, float lx, float ly, float lz, float top, float headroom)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return "Slime stack " + verb + " (ship): " + rider + " slime on a " + baseKind + " slime (" + up.ToString(ci) + " up), ship-local ("
                + lx.ToString("0.0", ci) + ", " + ly.ToString("0.0", ci) + ", " + lz.ToString("0.0", ci) + "), top " + top.ToString("0.00", ci)
                + " m under " + headroom.ToString("0.00", ci) + " m.";
        }

        /// <summary>Why a join on the ship did not happen. The counts go in the debug log.</summary>
        public enum ShipJoinRefusal { None, NotInRoom, MapNotReady, NotIdle, NoBase, Blocked, TooLow, Monster, HoldRefused }

        /// <summary>The first fact of the joiner that refuses a ship join, as text, or null when the joiner itself is fine.</summary>
        public static string? NotIdleTerm(in StackFacts f)
        {
            if (f.Dead) return "Dead";
            if (f.HasJob) return "Job";
            if (f.MonsterNear) return "Monster";
            if (f.InFacility) return "Facility";
            if (f.TooBig) return "TooBig";
            if (!f.Resting) return "Moving";
            if (f.Hopping) return "Hopping";
            if (f.Floating) return "Floating";
            if (f.InChain) return "Chain";
            if (f.Launching) return "Launching";
            if (f.Held) return "Held";
            if (f.Scared) return "Scared";
            if (f.HurtRecent) return "Hurt";
            if (f.Fed) return "Fed";
            return null;
        }

        /// <summary>The refusal of the joiner's own facts, or None. <paramref name="mapReady"/> is the walk map state.</summary>
        public static ShipJoinRefusal ShipRefusal(in StackFacts f, bool mapReady)
        {
            if (!f.InRoom) return ShipJoinRefusal.NotInRoom;
            if (!mapReady) return ShipJoinRefusal.MapNotReady;
            if (!MayRide(f, StackPlace.Ship)) return ShipJoinRefusal.NotIdle;
            return ShipJoinRefusal.None;
        }

        /// <summary>The debug line for a ship join refusal. <paramref name="counts"/> is the text of all counts, most frequent first.</summary>
        public static string RefusalLine(ShipJoinRefusal why, int total, string counts, string detail)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return "Ship stack refused (" + why + (detail.Length > 0 ? ": " + detail : "") + "): " + total.ToString(ci) + " so far, " + counts + ".";
        }

        /// <summary>The refusal line with the invite counts after it: "invites sent 9, accepted 3, refused Busy 4, Far 2".</summary>
        public static string RefusalLine(ShipJoinRefusal why, int total, string counts, string detail, string invites) =>
            RefusalLine(why, total, counts, detail).TrimEnd('.') + "; " + invites + ".";

        /// <summary>The invite part of the log line. <paramref name="refused"/> is the refusal text, most frequent first, or empty.</summary>
        public static string InviteText(int sent, int accepted, string refused) =>
            "invites sent " + sent.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", accepted " + accepted.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ", refused " + (refused.Length > 0 ? refused : "none");

        /// <summary>A base with room that sees a lone larger idle slime in reach breaks up: its slimes then join the larger base by size.</summary>
        public static bool Rebase(in StackFacts baseFacts, int riders, IReadOnlyList<StackCandidate> others)
        {
            if (riders == 0 || baseFacts.TooBig) return false;
            for (int i = 0; i < others.Count; i++)
            {
                var o = others[i];
                if (o.Facts.Id == baseFacts.Id || o.Distance > JoinReach || o.Riders != 0) continue;
                if (!MayBeBase(o.Facts, 0) || o.Facts.TooBig) continue;
                if (Larger(o.Facts, baseFacts) && riders + 1 <= RiderCap(false)) return true;
            }
            return false;
        }

        /// <summary>Seconds after which a seated rider probes for a job even if no signal changed.</summary>
        public const float LeaseCeiling = 240f;

        /// <summary>
        /// A rider whose lease is over probes for a job when its kind's signals changed (at most once per <see cref="NapRules.ProbeSeconds"/>)
        /// or when <see cref="LeaseCeiling"/> seconds passed since the last probe. The probe itself never makes the rider leave.
        /// </summary>
        public static bool ProbeDue(bool leaseOver, bool signalChanged, float secondsSinceProbe, bool shipNoJobs = false) =>
            !shipNoJobs && leaseOver && ((signalChanged && secondsSinceProbe >= NapRules.ProbeSeconds) || secondsSinceProbe >= LeaseCeiling);

        /// <summary>A rider leaves only when a job really started for it. A changed signal alone, or a long ride, is no reason.</summary>
        public static bool LeaseLeave(bool leaseOver, bool jobTaken) => leaseOver && jobTaken;

        /// <summary>
        /// The "held" input of a job start. A rider sits in the mod's own friendly hold: that hold is no reason to refuse a job,
        /// or the rider could never start one and leave. Any other hold still refuses.
        /// </summary>
        public static bool JobHeld(bool captured, bool ownHold) => captured && !ownHold;

        public static StackLeave RebaseReason => StackLeave.BiggerBase;

        /// <summary>Seconds until the top rider hops. <paramref name="roll"/> is 0 to 1.</summary>
        public static float NextHop(float roll) => HopMin + Clamp01(roll) * (HopMax - HopMin);

        /// <summary>Seconds until a slime that found no base looks again. <paramref name="roll"/> is 0 to 1.</summary>
        public static float NextTry(float roll) => RetryMin + Clamp01(roll) * (RetryMax - RetryMin);

        /// <summary>Seconds a rider may ride before it thinks about jobs again. <paramref name="roll"/> is 0 to 1.</summary>
        public static float Lease(float roll) => LeaseMin + Clamp01(roll) * (LeaseMax - LeaseMin);

        /// <summary>Height of the happy hop <paramref name="t"/> seconds after it started. Zero outside the hop.</summary>
        public static float HopOffset(float t) => HopOffset(t, OpenRoom);

        /// <summary>Hop height limited by the free room above the stack. No room, no hop.</summary>
        public static float HopOffset(float t, float room)
        {
            if (t <= 0f || t >= HopSeconds) return 0f;
            float u = t / HopSeconds;
            return LimitedHop(room, HopHeight) * 4f * u * (1f - u);
        }

        /// <summary>Extra height while a slime hops up onto its seat.</summary>
        public static float JoinArc(float t) => JoinArc(t, OpenRoom);

        /// <summary>Join arc limited by the free room above the stack. Low ceiling, low arc.</summary>
        public static float JoinArc(float t, float room)
        {
            if (t <= 0f || t >= JoinSeconds) return 0f;
            float u = t / JoinSeconds;
            return Math.Min(JoinHeight, Math.Max(0f, room)) * 4f * u * (1f - u);
        }

        /// <summary>
        /// World position of a stack seat: base position plus the column height along the base's own up axis, plus the sway along its right axis.
        /// Using the base axes (not world up) keeps the rider fixed relative to the base while the ship moves or tilts.
        /// </summary>
        public static (float X, float Y, float Z) SeatWorld((float X, float Y, float Z) basePos, (float X, float Y, float Z) baseUp,
            (float X, float Y, float Z) baseRight, float column, float sway) =>
            (basePos.X + baseUp.X * column + baseRight.X * sway,
             basePos.Y + baseUp.Y * column + baseRight.Y * sway,
             basePos.Z + baseUp.Z * column + baseRight.Z * sway);

        /// <summary>Sideways sway of a seat in metres: a few centimetres, higher seats sway more, each slime on its own phase.</summary>
        public static float Sway(int index, float time, ulong id)
        {
            float phase = (id % 17) * 0.37f;
            return SwayMeters * Math.Min(index, 3) / 3f * (float)Math.Sin(time * 1.3f + phase);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
