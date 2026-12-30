using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum DecorShape { Sphere, Cylinder, Cube, Torus }

    /// <summary>Where a part lives. Hat parts sit above the brow and hide from a player who holds the baby. Steam moves. The Beacon dome flashes.</summary>
    public enum DecorGroup { Hat, Side, Steam, Beacon, Pocket }

    public enum DecorColor
    {
        Navy, NavyDark, Gold, Black, WingPale, Iron, RedHelmet, RedDark, WhiteStripe, LampYellow, Cherry, StemGreen, Cream, Brown,
        ScoutTan, ScoutBand, ChefWhite, PurpleDark, SteamPale, BeaconBase, BeaconCyan, Berry, Leaf, BasketTan, TagString, Canvas, Flap, Bedroll, Leather,
    }

    public struct Vec3
    {
        public float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static implicit operator (float X, float Y, float Z)(Vec3 v) => (v.X, v.Y, v.Z);
    }

    /// <summary>One added shape in body space (radius 1, top y 1, face on +z). Scale first, then rotate by Euler degrees (as Unity), then move.</summary>
    public struct DecorPart
    {
        public string Name;
        public DecorShape Shape;
        public Vec3 Pos, Euler, Scale;
        public float TorusMajor, TorusMinor, TorusArcDeg, TorusStartDeg;
        public DecorColor Color;
        public DecorGroup Group;

        /// <summary>The largest half size, in body units. Small parts cast no shadow.</summary>
        public float Extent => Shape == DecorShape.Torus ? (TorusMajor + TorusMinor) * Math.Max(Scale.X, Scale.Z) : Math.Max(Scale.X, Math.Max(Scale.Y, Scale.Z));

        /// <summary>True when a body-space point lies inside the part. Sphere, cylinder and cube only. A torus never contains a point here.</summary>
        public bool Contains(float x, float y, float z)
        {
            if (Shape == DecorShape.Torus) return false;
            // Undo move and rotation, then scale.
            var q = InverseRotate((x - Pos.X, y - Pos.Y, z - Pos.Z), (Euler.X, Euler.Y, Euler.Z));
            float lx = q.X / Scale.X, ly = q.Y / Scale.Y, lz = q.Z / Scale.Z;
            switch (Shape)
            {
                case DecorShape.Sphere: return lx * lx + ly * ly + lz * lz <= 1f;
                case DecorShape.Cylinder: return lx * lx + lz * lz <= 1f && Math.Abs(ly) <= 1f;
                default: return Math.Abs(lx) <= 1f && Math.Abs(ly) <= 1f && Math.Abs(lz) <= 1f;
            }
        }

        private static (float X, float Y, float Z) InverseRotate((float X, float Y, float Z) v, (float X, float Y, float Z) e)
        {
            // The forward rotation is Ry(Rx(Rz(v))). The inverse undoes y, then x, then z.
            var a = DecorMesh.Rotate(v, (0f, -e.Y, 0f));
            a = DecorMesh.Rotate(a, (-e.X, 0f, 0f));
            return DecorMesh.Rotate(a, (0f, 0f, -e.Z));
        }
    }

    /// <summary>
    /// The shapes each kind wears, as pure data in body space. Every one is a child of the body, so it follows squash, growth and size.
    /// </summary>
    public static class SlimeDecor
    {
        public static (float R, float G, float B) Rgb(DecorColor c)
        {
            switch (c)
            {
                case DecorColor.Navy: return (0.1f, 0.14f, 0.36f);
                case DecorColor.NavyDark: return (0.04f, 0.06f, 0.2f);
                case DecorColor.Gold: return (0.95f, 0.75f, 0.15f);
                case DecorColor.Black: return (0.05f, 0.05f, 0.06f);
                case DecorColor.WingPale: return (0.92f, 0.96f, 1f);
                case DecorColor.Iron: return (0.14f, 0.14f, 0.16f);
                case DecorColor.RedHelmet: return (0.85f, 0.1f, 0.1f);
                case DecorColor.RedDark: return (0.5f, 0.05f, 0.07f);
                case DecorColor.WhiteStripe: return (0.96f, 0.96f, 0.96f);
                case DecorColor.LampYellow: return (1f, 0.95f, 0.6f);
                case DecorColor.Cherry: return (0.8f, 0.05f, 0.12f);
                case DecorColor.StemGreen: return (0.2f, 0.5f, 0.15f);
                case DecorColor.Cream: return (0.97f, 0.93f, 0.8f);
                case DecorColor.Brown: return (0.36f, 0.22f, 0.1f);
                case DecorColor.ScoutTan: return (0.78f, 0.62f, 0.36f);
                case DecorColor.ScoutBand: return (0.3f, 0.18f, 0.08f);
                case DecorColor.ChefWhite: return (0.97f, 0.97f, 0.95f);
                case DecorColor.PurpleDark: return (0.3f, 0.12f, 0.4f);
                case DecorColor.SteamPale: return (0.95f, 0.96f, 1f);
                case DecorColor.BeaconBase: return (0.12f, 0.12f, 0.14f);
                case DecorColor.BeaconCyan: return (0.2f, 0.95f, 1f);
                case DecorColor.Berry: return (0.62f, 0.1f, 0.35f);
                case DecorColor.Leaf: return (0.14f, 0.45f, 0.12f);
                case DecorColor.BasketTan: return (0.55f, 0.38f, 0.18f);
                case DecorColor.Canvas: return (0.45f, 0.51f, 0.29f);
                case DecorColor.Flap: return (0.25f, 0.29f, 0.15f);
                case DecorColor.Bedroll: return (0.78f, 0.48f, 0.23f);
                case DecorColor.Leather: return (0.23f, 0.13f, 0.06f);
                default: return (0.45f, 0.35f, 0.2f); // TagString
            }
        }

        /// <summary>The wing colour lets light through. The lamp and the dome glow.</summary>
        public static bool IsSeeThrough(DecorColor c) => c == DecorColor.WingPale;
        public static bool IsEmissive(DecorColor c) => c == DecorColor.LampYellow || c == DecorColor.BeaconCyan;
        public const float WingAlpha = 0.45f;

        /// <summary>The surface height of the body dome at a horizontal distance from the axis.</summary>
        public static float Dome(float r) => (float)Math.Sqrt(Math.Max(0f, 1f - r * r));

        private static DecorPart P(string name, DecorShape shape, DecorColor color, DecorGroup group, float px, float py, float pz, float sx, float sy, float sz,
            float ex = 0f, float ey = 0f, float ez = 0f)
            => new DecorPart { Name = name, Shape = shape, Color = color, Group = group, Pos = new Vec3(px, py, pz), Scale = new Vec3(sx, sy, sz), Euler = new Vec3(ex, ey, ez) };

        private static DecorPart Ball(string name, DecorColor c, DecorGroup g, float x, float y, float z, float rx, float ry, float rz, float ex = 0f, float ey = 0f, float ez = 0f)
            => P(name, DecorShape.Sphere, c, g, x, y, z, rx, ry, rz, ex, ey, ez);

        private static DecorPart Cyl(string name, DecorColor c, DecorGroup g, float x, float y, float z, float r, float halfH, float ex = 0f, float ey = 0f, float ez = 0f)
            => P(name, DecorShape.Cylinder, c, g, x, y, z, r, halfH, r, ex, ey, ez);

        private static DecorPart Box(string name, DecorColor c, DecorGroup g, float x, float y, float z, float hx, float hy, float hz, float ex = 0f, float ey = 0f, float ez = 0f)
            => P(name, DecorShape.Cube, c, g, x, y, z, hx, hy, hz, ex, ey, ez);

        private static DecorPart Ring(string name, DecorColor c, DecorGroup g, float x, float y, float z, float major, float minor, float ex = 0f, float ey = 0f, float ez = 0f,
            float arc = 360f, float start = 0f)
        {
            var p = P(name, DecorShape.Torus, c, g, x, y, z, 1f, 1f, 1f, ex, ey, ez);
            p.TorusMajor = major; p.TorusMinor = minor; p.TorusArcDeg = arc; p.TorusStartDeg = start;
            return p;
        }

        /// <summary>A rib on a meridian of the sphere: elevation e0..e1 degrees at azimuth phi (0 is the front, 90 is +x).</summary>
        private static DecorPart Rib(string name, DecorColor c, DecorGroup g, float radius, float minor, float e0, float e1, float phi)
            => Ring(name, c, g, 0f, 0f, 0f, radius, minor, 90f, phi - 90f, 0f, e1 - e0, -e1);

        /// <summary>A thin pole from <paramref name="b"/> leaning by <paramref name="leanDeg"/> about z. The tip is at length from the base.</summary>
        private static (DecorPart Pole, Vec3 Tip) Pole(string name, DecorColor c, DecorGroup g, Vec3 b, float length, float radius, float leanDeg)
        {
            double a = leanDeg * Math.PI / 180.0;
            var dir = new Vec3(-(float)Math.Sin(a), (float)Math.Cos(a), 0f);
            var tip = new Vec3(b.X + dir.X * length, b.Y + dir.Y * length, b.Z);
            var mid = new Vec3(b.X + dir.X * length * 0.5f, b.Y + dir.Y * length * 0.5f, b.Z);
            return (Cyl(name, c, g, mid.X, mid.Y, mid.Z, radius, length * 0.5f, 0f, 0f, leanDeg), tip);
        }

        private static readonly Dictionary<SlimeType, IReadOnlyList<DecorPart>> Cache = new Dictionary<SlimeType, IReadOnlyList<DecorPart>>();

        /// <summary>The parts for a kind, in body space. Empty for an unknown kind.</summary>
        public static IReadOnlyList<DecorPart> For(SlimeType kind)
        {
            lock (Cache)
            {
                if (!Cache.TryGetValue(kind, out var list)) Cache[kind] = list = Make(kind);
                return list;
            }
        }

        // Radius one. Each leg starts on the dome and meets the horizontal grip at y 1.24.
        public static readonly IReadOnlyList<DecorPart> ClassicHandle = new[]
        {
            Cyl("HandleL", DecorColor.Brown, DecorGroup.Hat, -0.28f, 1.10f, 0f, 0.05f, 0.14f),
            Cyl("HandleR", DecorColor.Brown, DecorGroup.Hat, 0.28f, 1.10f, 0f, 0.05f, 0.14f),
            Cyl("HandleTop", DecorColor.Brown, DecorGroup.Hat, 0f, 1.24f, 0f, 0.05f, 0.33f, ez: 90f),
        };

        private const float PocketBack = 0.91f;

        /// <summary>Stretch the pocket and flap together, keeping the back seam against the body.</summary>
        public static (float Width, float Depth, float OffsetZ) PocketFit(bool loaded)
            => loaded ? (1.24f, 2f, -PocketBack) : (1f, 1f, 0f);

        private static void AddPocket(List<DecorPart> parts)
        {
            // A padded rectangle with rounded seams. All pieces bake in body space, including the flap.
            const DecorGroup group = DecorGroup.Pocket;
            const DecorColor cloth = DecorColor.Canvas;
            const float y = -0.21f, w = 0.27f, h = 0.05f, r = 0.07f, z = PocketBack + r;
            parts.Add(Box("Pocket", cloth, group, 0f, y, z, w, h, r));
            foreach (int side in new[] { -1, 1 })
            {
                parts.Add(Cyl("PocketEdge" + side, cloth, group, 0f, y + side * h, z, r, w, ez: 90f));
                parts.Add(Cyl("PocketSide" + side, cloth, group, side * w, y, z, r, h));
                foreach (int end in new[] { -1, 1 })
                    parts.Add(Ball("PocketCorner" + side + "_" + end, cloth, group, side * w, y + end * h, z, r, r, r));
            }
            parts.Add(Box("Flap", DecorColor.Flap, group, 0f, y + h, z + r, 0.31f, 0.012f, 0.009f));
        }

        public const int SteamPuffCount = 3;

        private static IReadOnlyList<DecorPart> Make(SlimeType kind)
        {
            var l = new List<DecorPart>();
            const DecorGroup Hat = DecorGroup.Hat, Side = DecorGroup.Side;
            switch (kind)
            {
                case SlimeType.Equipment:
                    l.Add(Ball("Cap", DecorColor.Navy, Hat, 0f, 0.95f, 0f, 0.72f, 0.34f, 0.72f));
                    l.Add(Cyl("Visor", DecorColor.NavyDark, Hat, 0f, 0.9f, 0.58f, 0.24f, 0.022f, 10f));
                    l.Add(Cyl("Badge", DecorColor.Gold, Hat, 0f, 0.97f, 0.7f, 0.065f, 0.015f, 90f));
                    break;
                case SlimeType.BeeLover:
                    foreach (int s in new[] { -1, 1 })
                    {
                        var (pole, tip) = Pole(s < 0 ? "AntennaL" : "AntennaR", DecorColor.Black, Hat, new Vec3(0.16f * s, 0.95f, 0.1f), 0.5f, 0.022f, -20f * s);
                        l.Add(pole);
                        l.Add(Ball(s < 0 ? "AntennaTipL" : "AntennaTipR", DecorColor.Black, Hat, tip.X, tip.Y, tip.Z, 0.06f, 0.06f, 0.06f));
                        l.Add(Ball(s < 0 ? "WingL" : "WingR", DecorColor.WingPale, Side, 0.98f * s, 0.3f, -0.25f, 0.42f, 0.03f, 0.24f, 0f, 0f, 25f * s));
                    }
                    break;
                case SlimeType.Lantern:
                    l.Add(Ring("CageRingBrow", DecorColor.Iron, Side, 0f, 0.81f, 0f, 0.62f, 0.035f));
                    l.Add(Ring("CageRingLow", DecorColor.Iron, Side, 0f, -0.31f, 0f, 0.98f, 0.035f));
                    foreach (int az in new[] { 90, 150, 210, 270 })
                        l.Add(Rib("CageRib" + az, DecorColor.Iron, Side, 1.03f, 0.03f, -18f, 54f, az));
                    l.Add(Cyl("CageCap", DecorColor.Iron, Hat, 0f, 1.03f, 0f, 0.3f, 0.055f));
                    l.Add(Ring("CageHandle", DecorColor.Iron, Hat, 0f, 1.2f, 0f, 0.13f, 0.025f, 90f, 0f, 0f));
                    break;
                case SlimeType.Scout:
                    l.Add(Cyl("HatBrim", DecorColor.ScoutTan, Hat, 0f, 0.88f, 0f, 0.95f, 0.025f));
                    l.Add(Ball("HatCrown", DecorColor.ScoutTan, Hat, 0f, 0.95f, 0f, 0.5f, 0.36f, 0.5f));
                    l.Add(Cyl("HatBand", DecorColor.ScoutBand, Hat, 0f, 0.93f, 0f, 0.515f, 0.05f));
                    break;
                case SlimeType.Medic:
                    l.Add(Ball("Cherry", DecorColor.Cherry, Hat, 0f, 1.1f, 0f, 0.15f, 0.15f, 0.15f));
                    l.Add(Cyl("CherryStem", DecorColor.StemGreen, Hat, 0.04f, 1.3f, 0f, 0.012f, 0.13f, 0f, 0f, -18f));
                    break;
                case SlimeType.Rescue:
                    l.Add(Ball("Helmet", DecorColor.RedHelmet, Hat, 0f, 1f, 0f, 0.78f, 0.4f, 0.78f));
                    l.Add(Ball("HelmetStripe", DecorColor.WhiteStripe, Hat, 0f, 1f, 0f, 0.085f, 0.415f, 0.795f));
                    l.Add(Ring("HelmetBrim", DecorColor.RedDark, Hat, 0f, 0.82f, 0f, 0.7f, 0.04f));
                    l.Add(Cyl("HelmetLamp", DecorColor.LampYellow, Hat, 0f, 0.93f, 0.77f, 0.09f, 0.05f, 85f));
                    break;
                case SlimeType.Porter:
                    l.Add(Cyl("Bedroll", DecorColor.Bedroll, Hat, 0f, 1.16f, 0f, 0.18f, 0.79f, ez: 90f));
                    foreach (int side in new[] { -1, 1 })
                        l.Add(Cyl(side < 0 ? "TieL" : "TieR", DecorColor.Leather, Hat, side * 0.48f, 1.16f, 0f, 0.19f, 0.032f, ez: 90f));
                    AddPocket(l);
                    break;
                case SlimeType.Scavenger:
                    l.Add(Box("ZipperPull", DecorColor.Cream, Side, 0f, 0.82f, 0.6f, 0.028f, 0.05f, 0.012f, -53f));
                    l.Add(Cyl("TagString", DecorColor.TagString, Side, -0.98f, 0.12f, 0.2f, 0.008f, 0.1f));
                    l.Add(Box("ToeTag", DecorColor.Cream, Side, -1.0f, -0.05f, 0.2f, 0.02f, 0.08f, 0.055f));
                    break;
                case SlimeType.Casino:
                    l.Add(Cyl("TopHatCrown", DecorColor.Black, Hat, 0f, 1.15f, 0f, 0.36f, 0.28f));
                    l.Add(Cyl("TopHatBrim", DecorColor.Black, Hat, 0f, 0.93f, 0f, 0.62f, 0.025f));
                    l.Add(Cyl("TopHatBand", DecorColor.Gold, Hat, 0f, 1.0f, 0f, 0.372f, 0.05f));
                    break;
                case SlimeType.Distraction:
                    l.Add(Cyl("BeaconBase", DecorColor.BeaconBase, Hat, 0f, 1.0f, 0f, 0.3f, 0.07f));
                    l.Add(Ball("BeaconDome", DecorColor.BeaconCyan, DecorGroup.Beacon, 0f, 1.1f, 0f, 0.22f, 0.2f, 0.22f));
                    break;
                case SlimeType.Forager:
                    l.Add(Ring("BasketHandle", DecorColor.BasketTan, Hat, 0f, 0.1f, 0f, 1.08f, 0.04f, 90f, 0f, 0f, 180f, -180f));
                    l.Add(Ball("BerryA", DecorColor.Berry, Hat, -0.22f, 0.96f, 0.28f, 0.11f, 0.11f, 0.11f));
                    l.Add(Ball("BerryB", DecorColor.Berry, Hat, 0.18f, 0.98f, 0.22f, 0.11f, 0.11f, 0.11f));
                    l.Add(Ball("BerryC", DecorColor.Berry, Hat, 0f, 1.04f, 0.03f, 0.11f, 0.11f, 0.11f));
                    l.Add(Ball("Leaf", DecorColor.Leaf, Hat, -0.03f, 1.02f, 0.16f, 0.2f, 0.02f, 0.1f, 0f, 0f, 15f));
                    break;
                case SlimeType.Cooking:
                    l.Add(Cyl("ChefBand", DecorColor.ChefWhite, Hat, 0f, 1.0f, 0f, 0.45f, 0.15f));
                    l.Add(Ball("ChefPuff", DecorColor.ChefWhite, Hat, 0f, 1.42f, 0f, 0.65f, 0.4f, 0.65f));
                    l.Add(Ring("PotHandleL", DecorColor.PurpleDark, Side, -1.03f, 0.1f, 0f, 0.16f, 0.035f, 90f, 0f, 0f));
                    l.Add(Ring("PotHandleR", DecorColor.PurpleDark, Side, 1.03f, 0.1f, 0f, 0.16f, 0.035f, 90f, 0f, 0f));
                    for (int i = 0; i < SteamPuffCount; i++)
                        l.Add(Ball("Steam" + i, DecorColor.SteamPale, DecorGroup.Steam, SteamX[i], 1.85f, SteamZ[i], 0.09f, 0.09f, 0.09f));
                    break;
            }
            return l;
        }

        private static readonly float[] SteamX = { -0.2f, 0.05f, 0.22f }, SteamZ = { 0f, 0.12f, -0.06f };

        public const float SteamSeconds = 1.8f, SteamRise = 0.35f;

        /// <summary>One steam puff at time t: how far it has risen and its size factor. It grows, then shrinks to nothing, then starts again.</summary>
        public static (float Rise, float Scale) SteamPuff(float t, int index)
        {
            float phase = t / SteamSeconds + index / (float)SteamPuffCount;
            phase -= (float)Math.Floor(phase);
            return (SteamRise * phase, (float)Math.Sin(Math.PI * phase));
        }

        public const float BeaconHz = 2f;

        /// <summary>True when the beacon dome is lit: only while distracting, on and off about twice a second.</summary>
        public static bool BeaconLit(float time, bool distracting) => distracting && ((int)Math.Floor(time * BeaconHz * 2f) & 1) == 0;

        /// <summary>True when a part group hides while a player holds the baby: it blocks the view above the head.</summary>
        public static bool HidesWhenHeld(DecorGroup g) => g != DecorGroup.Side && g != DecorGroup.Pocket;

        /// <summary>Small parts cast no shadow.</summary>
        public const float ShadowMinExtent = 0.15f;
    }
}
