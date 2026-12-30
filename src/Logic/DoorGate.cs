using System;

namespace GoodForBusiness.Logic
{
    /// <summary>How a slime got across the ship doorway. The cause goes into the crossing log line.</summary>
    public enum DoorCross { Hop, Squeeze, FloorJump, LadderJump, StuckJump, Nudge, Teleport, Launch, FlyHome, DoorShot, CargoSpit, ReturnInside, Trip }

    /// <summary>
    /// The one rule for a shut ship door: no slime crosses the doorway in either direction except by an intended passage.
    /// Pure logic. The host wrapper (ShipDoorGate) feeds it the ship state and the doorway.
    /// </summary>
    public static class DoorGate
    {
        /// <summary>Extra width each side of the measured doorway, so a hop that grazes a jamb is still caught.</summary>
        public const float SidePad = 0.4f;
        /// <summary>Extra height above and below the doorway that still counts, so an upper deck does not.</summary>
        public const float Band = 0.5f;
        /// <summary>How far along the door line, either side of its centre, a slime still counts as on the outer deck.</summary>
        public const float DeckReach = 8f;
        /// <summary>How far out from the door plane a slime still counts as on the outer deck.</summary>
        public const float DeckDepth = 12f;

        /// <summary>True in orbit, on the descent, landed with the door shut, and on take-off.</summary>
        public static bool Shut(bool inShipPhase, bool shipHasLanded, bool doorsClosed, bool shipIsLeaving)
        {
            if (shipIsLeaving || inShipPhase || !shipHasLanded) return true;
            return doorsClosed;
        }

        /// <summary>Whether a crossing of this cause may happen. Open door: everything. Shut door: only the intended passages.</summary>
        public static bool Allowed(DoorCross cause, bool shut)
        {
            if (!shut) return true;
            switch (cause)
            {
                case DoorCross.Launch:
                case DoorCross.FlyHome:
                case DoorCross.DoorShot:
                case DoorCross.CargoSpit:
                case DoorCross.ReturnInside:
                case DoorCross.Teleport:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The doorway the gate guards: the exit doorway, widened to the measured door panels when those are wider, plus the side pad.
        /// </summary>
        public static ShotDoorway GateDoorway(ShotDoorway exit, float panelWidth, float panelTop)
        {
            float half = Math.Max(exit.HalfWidth, panelWidth * 0.5f) + SidePad;
            return new ShotDoorway(exit.Centre, exit.NormalX, exit.NormalZ, half, exit.Bottom, Math.Max(exit.Top, panelTop));
        }

        /// <summary>True when the straight path a to b crosses the door plane between the jambs (inside to outside, or the reverse), within the height band.</summary>
        public static bool Crosses(P3 a, P3 b, ShotDoorway way, float padSide = 0f, float band = Band)
        {
            float sa = way.Side(a), sb = way.Side(b);
            bool cross = (sa > 0f && sb <= 0f) || (sa <= 0f && sb > 0f);
            if (!cross) return false;
            float t = sa / (sa - sb);
            float px = a.X + (b.X - a.X) * t, py = a.Y + (b.Y - a.Y) * t, pz = a.Z + (b.Z - a.Z) * t;
            float lateral = (px - way.Centre.X) * -way.NormalZ + (pz - way.Centre.Z) * way.NormalX;
            if (Math.Abs(lateral) > way.HalfWidth + padSide) return false;
            return py >= way.Bottom - band && py <= way.Top + band;
        }

        /// <summary>True when the path goes from the inside of the plane to the outside.</summary>
        public static bool Outward(P3 a, ShotDoorway way) => way.Side(a) <= 0f;

        /// <summary>True when the point lies on the outer deck: outside the door plane, in front of the doorway, at door height.</summary>
        public static bool IsOuter(P3 p, ShotDoorway way, float band = Band)
        {
            float side = way.Side(p);
            if (side <= 0.1f || side > DeckDepth) return false;
            float lateral = (p.X - way.Centre.X) * -way.NormalZ + (p.Z - way.Centre.Z) * way.NormalX;
            if (Math.Abs(lateral) > DeckReach) return false;
            return p.Y >= way.Bottom - band && p.Y <= way.Top + band;
        }

        public static string Line(DoorCross cause, bool outward, P3 a, P3 b) =>
            FormattableString.Invariant($"Slime crossed the ship door {(outward ? "outward" : "inward")} by {Name(cause)}: ship-local ({a.X:0.00}, {a.Y:0.00}, {a.Z:0.00}) -> ({b.X:0.00}, {b.Y:0.00}, {b.Z:0.00}).");

        public static string RefusalLine(DoorCross cause, P3 a, P3 b) =>
            FormattableString.Invariant($"Slime held back by the shut ship door ({Name(cause)}): ship-local ({a.X:0.00}, {a.Y:0.00}, {a.Z:0.00}) -> ({b.X:0.00}, {b.Y:0.00}, {b.Z:0.00}).");

        public static string ReturnLine(P3 from, P3 to) =>
            FormattableString.Invariant($"Slime outside a shut door: returned inside, ship-local ({from.X:0.00}, {from.Y:0.00}, {from.Z:0.00}) -> ({to.X:0.00}, {to.Y:0.00}, {to.Z:0.00}).");

        public static string Name(DoorCross cause)
        {
            switch (cause)
            {
                case DoorCross.FloorJump: return "floor jump";
                case DoorCross.LadderJump: return "ladder jump";
                case DoorCross.StuckJump: return "stuck jump";
                case DoorCross.FlyHome: return "fly-home";
                case DoorCross.DoorShot: return "door shot";
                case DoorCross.CargoSpit: return "cargo spit";
                case DoorCross.ReturnInside: return "return inside";
                default: return cause.ToString().ToLowerInvariant();
            }
        }
    }
}
