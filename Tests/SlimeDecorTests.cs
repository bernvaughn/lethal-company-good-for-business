using System;
using System.Linq;
using System.Numerics;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>The shapes each kind wears: placement, counts, timing and the pure mesh.</summary>
    public class SlimeDecorTests
    {
        private static readonly SlimeType[] Kinds = Enum.GetValues(typeof(SlimeType)).Cast<SlimeType>().Where(k => k != SlimeType.None).ToArray();

        [Fact]
        public void EveryKindHasParts()
        {
            foreach (var k in Kinds) Assert.NotEmpty(SlimeDecor.For(k));
            Assert.Empty(SlimeDecor.For(SlimeType.None));
        }

        [Fact]
        public void DistractionHasOneBeaconAndCookingTwoOrThreeSteamPuffs()
        {
            Assert.Single(SlimeDecor.For(SlimeType.Distraction), p => p.Group == DecorGroup.Beacon);
            Assert.InRange(SlimeDecor.For(SlimeType.Cooking).Count(p => p.Group == DecorGroup.Steam), 2, 3);
            foreach (var k in Kinds.Where(k => k != SlimeType.Cooking)) Assert.DoesNotContain(SlimeDecor.For(k), p => p.Group == DecorGroup.Steam);
            foreach (var k in Kinds.Where(k => k != SlimeType.Distraction)) Assert.DoesNotContain(SlimeDecor.For(k), p => p.Group == DecorGroup.Beacon);
        }

        [Fact]
        public void CookingHasTwoHandlesAndTheChefHat()
        {
            var parts = SlimeDecor.For(SlimeType.Cooking);
            Assert.Equal(2, parts.Count(p => p.Name.StartsWith("PotHandle")));
            Assert.Contains(parts, p => p.Name == "ChefPuff");
            Assert.Contains(parts, p => p.Name == "ChefBand");
        }

        [Fact]
        public void LanternCageHasTwoRingsAndFourRibsNoneOverTheFace()
        {
            var parts = SlimeDecor.For(SlimeType.Lantern);
            Assert.Equal(2, parts.Count(p => p.Name.StartsWith("CageRing") && p.Name != "CageHandle" && p.Name != "CageRingX" && p.Name.StartsWith("CageRing")));
            var ribs = parts.Where(p => p.Name.StartsWith("CageRib")).ToList();
            Assert.Equal(4, ribs.Count);
            foreach (var rib in ribs)
            {
                var mesh = DecorMesh.Bake(new[] { rib });
                for (int i = 0; i < mesh.VertexCount; i++)
                {
                    float x = mesh.Positions[i * 3], y = mesh.Positions[i * 3 + 1], z = mesh.Positions[i * 3 + 2];
                    float az = (float)(Math.Atan2(x, z) * 180.0 / Math.PI); // 0 is the front
                    Assert.True(Math.Abs(az) > 54f + 5f, rib.Name + " is over the face at azimuth " + az);
                    Assert.InRange(y, -0.35f, 0.86f); // between the low ring and the brow ring
                    Assert.InRange(Math.Sqrt(x * x + y * y + z * z), 0.98f, 1.1f); // on the body
                }
            }
        }

        [Fact]
        public void RibsRunBetweenTheRings()
        {
            var rib = SlimeDecor.For(SlimeType.Lantern).First(p => p.Name == "CageRib90");
            var mesh = DecorMesh.Bake(new[] { rib });
            float lo = 9f, hi = -9f;
            for (int i = 0; i < mesh.VertexCount; i++) { lo = Math.Min(lo, mesh.Positions[i * 3 + 1]); hi = Math.Max(hi, mesh.Positions[i * 3 + 1]); }
            Assert.InRange(lo, -0.4f, -0.25f);
            Assert.InRange(hi, 0.78f, 0.9f);
        }

        [Fact]
        public void NoHatPartCoversTheEyesOrMouth()
        {
            // Sample the body surface on the face: eye and mouth rows, inside the face columns.
            foreach (var k in Kinds)
                foreach (var p in SlimeDecor.For(k).Where(p => p.Group == DecorGroup.Hat || p.Group == DecorGroup.Beacon))
                    for (float v = 0.45f; v <= SlimeShape.EyeV1; v += 0.02f)
                        for (float az = -54f; az <= 54f; az += 6f)
                        {
                            float y = (float)-Math.Cos(Math.PI * v), ring = (float)Math.Sin(Math.PI * v);
                            float x = ring * (float)Math.Sin(az * Math.PI / 180.0), z = ring * (float)Math.Cos(az * Math.PI / 180.0);
                            Assert.False(p.Contains(x, y, z), k + " " + p.Name + " covers the face at v " + v + " az " + az);
                        }
        }

        [Fact]
        public void EveryPartReachesTheUnitSurfaceIncludingTheClassicHandle()
        {
            foreach (var p in Kinds.SelectMany(SlimeDecor.For).Concat(SlimeDecor.ClassicHandle))
            {
                // Rings and ribs have a pivot in empty space. Check the actual baked geometry too.
                float radius = MathF.Sqrt(p.Pos.X * p.Pos.X + p.Pos.Y * p.Pos.Y + p.Pos.Z * p.Pos.Z);
                Assert.True(radius + p.Extent >= 1f, p.Name + " is buried at " + radius);
                var mesh = DecorMesh.Bake(new[] { p });
                float reach = 0f;
                for (int i = 0; i < mesh.Positions.Length; i += 3)
                {
                    float x = mesh.Positions[i], y = mesh.Positions[i + 1], z = mesh.Positions[i + 2];
                    reach = Math.Max(reach, x * x + y * y + z * z);
                }
                Assert.True(reach >= 1f, p.Name + " never reaches the surface");
            }
        }

        [Fact]
        public void ClassicHandleFeetStandOnTheDome()
        {
            var legs = SlimeDecor.ClassicHandle.Where(p => p.Name != "HandleTop").ToArray();
            Assert.Equal(2, legs.Length);
            foreach (var leg in legs)
                Assert.Equal(SlimeDecor.Dome(leg.Pos.X), leg.Pos.Y - leg.Scale.Y, 5);
        }

        [Fact]
        public void BackpackLeavesTheFaceClear()
        {
            var pack = SlimeDecor.For(SlimeType.Porter);
            Assert.Equal(2, pack.Count(p => p.Color == DecorColor.Leather));
            var roll = Assert.Single(pack, p => p.Color == DecorColor.Bedroll);
            Assert.InRange(roll.Pos.Y - roll.Scale.X, 0.97f, 1f);
            Assert.Contains(pack, p => p.Name == "Flap");
            Assert.DoesNotContain(pack, p => p.Name.StartsWith("Handle") || p.Name.Contains("Tag"));
            Assert.False(SlimeDecor.HidesWhenHeld(DecorGroup.Pocket));
            var pocket = DecorMesh.Bake(pack.Where(p => p.Group == DecorGroup.Pocket).ToArray());
            for (int i = 1; i < pocket.Positions.Length; i += 3)
                Assert.InRange(pocket.Positions[i], SlimeMesh.DefaultFloorY, -0.055f);
        }

        [Fact]
        public void LoadedPocketBulgesForwardAndWidensWithoutLeavingTheBody()
        {
            var pocket = DecorMesh.Bake(SlimeDecor.For(SlimeType.Porter).Where(p => p.Group == DecorGroup.Pocket).ToArray());
            var empty = SlimeDecor.PocketFit(false);
            var full = SlimeDecor.PocketFit(true);
            Assert.Equal((1f, 1f, 0f), empty);
            var z = pocket.Positions.Where((_, i) => i % 3 == 2).ToArray();
            Assert.Equal(z.Min(), z.Min() * full.Depth + full.OffsetZ, 5);
            Assert.True(z.Max() * full.Depth + full.OffsetZ > z.Max() + 0.1f);
            Assert.True(full.Width > empty.Width);
        }

        [Fact]
        public void PartsHaveAPositiveSize()
        {
            foreach (var k in Kinds)
                foreach (var p in SlimeDecor.For(k))
                {
                    Assert.True(p.Scale.X > 0f && p.Scale.Y > 0f && p.Scale.Z > 0f, k + " " + p.Name);
                    if (p.Shape == DecorShape.Torus) Assert.True(p.TorusMajor > 0f && p.TorusMinor > 0f && p.TorusArcDeg > 0f);
                }
        }

        [Fact]
        public void OnlyTheWingsLetLightThroughAndTwoPartsGlow()
        {
            Assert.True(SlimeDecor.IsSeeThrough(DecorColor.WingPale));
            Assert.Equal(new[] { DecorColor.LampYellow, DecorColor.BeaconCyan }, Enum.GetValues(typeof(DecorColor)).Cast<DecorColor>().Where(SlimeDecor.IsEmissive).ToArray());
        }

        [Fact]
        public void SteamLoopsAndEndsAtScaleZero()
        {
            for (int i = 0; i < SlimeDecor.SteamPuffCount; i++)
                for (float t = 0f; t < 6f; t += 0.07f)
                {
                    var (rise, scale) = SlimeDecor.SteamPuff(t, i);
                    Assert.InRange(rise, 0f, SlimeDecor.SteamRise + 1e-4f);
                    Assert.InRange(scale, 0f, 1f + 1e-4f);
                    var again = SlimeDecor.SteamPuff(t + SlimeDecor.SteamSeconds, i);
                    Assert.InRange(Math.Abs(rise - again.Rise), 0f, 0.002f); Assert.InRange(Math.Abs(scale - again.Scale), 0f, 0.005f);
                }
            Assert.Equal(0f, SlimeDecor.SteamPuff(0f - 0f + SlimeDecor.SteamSeconds * (1f - 0f / 3f), 0).Scale, 3);
            Assert.NotEqual(SlimeDecor.SteamPuff(0.3f, 0).Rise, SlimeDecor.SteamPuff(0.3f, 1).Rise);
            Assert.Equal(1f, SlimeDecor.SteamPuff(SlimeDecor.SteamSeconds * 0.5f, 0).Scale, 3);
        }

        [Fact]
        public void BeaconIsDarkUnlessDistractingAndFlashesTwiceASecond()
        {
            for (float t = 0f; t < 5f; t += 0.01f) Assert.False(SlimeDecor.BeaconLit(t, false));
            int risingEdges = 0; bool prev = false;
            for (float t = 0f; t < 10f; t += 0.005f)
            {
                bool lit = SlimeDecor.BeaconLit(t, true);
                if (lit && !prev) risingEdges++;
                prev = lit;
            }
            Assert.InRange(risingEdges, 19, 21);
        }

        [Fact]
        public void OnlySideShapesStayWhileHeld()
        {
            Assert.False(SlimeDecor.HidesWhenHeld(DecorGroup.Side));
            Assert.True(SlimeDecor.HidesWhenHeld(DecorGroup.Hat));
            Assert.True(SlimeDecor.HidesWhenHeld(DecorGroup.Steam));
            Assert.True(SlimeDecor.HidesWhenHeld(DecorGroup.Beacon));
        }

        [Fact]
        public void TorusHasTheRightVertexAndTriangleCountsAndRadius()
        {
            var t = DecorMesh.Torus(1f, 0.1f, 360f, 16, 6);
            Assert.Equal(17 * 7, t.VertexCount);
            Assert.Equal(16 * 6 * 2 * 3, t.Triangles.Length);
            for (int i = 0; i < t.VertexCount; i++)
            {
                float rr = (float)Math.Sqrt(t.Positions[i * 3] * t.Positions[i * 3] + t.Positions[i * 3 + 2] * t.Positions[i * 3 + 2]);
                Assert.InRange(rr, 0.9f - 1e-4f, 1.1f + 1e-4f);
                Assert.InRange(Math.Abs(t.Positions[i * 3 + 1]), 0f, 0.1f + 1e-4f);
            }
        }

        [Fact]
        public void TorusArcRunsFromItsStartAngle()
        {
            var t = DecorMesh.Torus(1f, 0.05f, 90f, 8, 4, 90f); // +z towards -x
            for (int i = 0; i < t.VertexCount; i++) Assert.True(t.Positions[i * 3 + 2] > -0.06f && t.Positions[i * 3] < 0.06f);
        }

        [Fact]
        public void EveryShapeFacesOutLikeTheBody()
        {
            float bodyVolume = DecorMesh.SignedVolume6(SlimeMesh.Build());
            Assert.True(bodyVolume != 0f);
            var shapes = new[] { ("sphere", DecorMesh.Sphere()), ("cylinder", DecorMesh.Cylinder()), ("cube", DecorMesh.Cube()), ("torus", DecorMesh.Torus(1f, 0.2f, 360f)) };
            foreach (var (name, m) in shapes)
                Assert.True(Math.Sign(DecorMesh.SignedVolume6(m)) == Math.Sign(bodyVolume), name + " winding differs from the body: " + DecorMesh.SignedVolume6(m));
            // A 12-sided prism of height two has volume 6. Reversing both caps still gives a positive volume.
            Assert.Equal(6f, DecorMesh.SignedVolume6(DecorMesh.Cylinder()) / 6f, 4);
        }

        private static IEnumerable<(Vector3 Centre, Vector3 Face)> Faces(SlimeMeshData mesh, string name)
        {
            var indices = mesh.Triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = new Vector3(mesh.Positions.AsSpan(3 * indices[i], 3));
                var b = new Vector3(mesh.Positions.AsSpan(3 * indices[i + 1], 3));
                var c = new Vector3(mesh.Positions.AsSpan(3 * indices[i + 2], 3));
                var face = Vector3.Cross(b - a, c - a);
                if (face.LengthSquared() < 1e-16f) continue; // Collapsed triangles at sphere poles.
                for (int j = i; j < i + 3; j++)
                {
                    var normal = new Vector3(mesh.Normals.AsSpan(3 * indices[j], 3));
                    Assert.True(Vector3.Dot(face, normal) > 0, $"{name} triangle {i / 3}, vertex {indices[j]}");
                }
                yield return ((a + b + c) / 3, face);
            }
        }

        [Fact]
        public void SolidFacesPointAwayFromTheOrigin()
        {
            foreach (var mesh in new[] { DecorMesh.Cube(), DecorMesh.Sphere(), DecorMesh.Cylinder(12), DecorMesh.Cylinder(24) })
                foreach (var (centre, face) in Faces(mesh, "solid"))
                    Assert.True(Vector3.Dot(centre, face) > 0);
        }

        [Theory]
        [InlineData(12)]
        [InlineData(24)]
        public void CylinderCapsFaceUpAndDown(int segments)
        {
            int top = 0, bottom = 0;
            foreach (var (centre, face) in Faces(DecorMesh.Cylinder(segments), "cylinder"))
            {
                if (centre.Y == 1f) { Assert.True(face.Y > 0); top++; }
                if (centre.Y == -1f) { Assert.True(face.Y < 0); bottom++; }
            }
            Assert.Equal(segments, top);
            Assert.Equal(segments, bottom);
        }

        [Theory]
        [InlineData(1f, 0.2f, 360f, 16, 6, 0f)]
        [InlineData(1f, 0.05f, 90f, 8, 4, 90f)]
        [InlineData(1.08f, 0.04f, 180f, 16, 6, -180f)]
        public void RingFacesPointAwayFromTheTubeAndCapsFaceAlongTheArc(float major, float minor, float arc, int segments, int sides, float start)
        {
            var mesh = DecorMesh.Torus(major, minor, arc, segments, sides, start);
            int ends = arc < 360 ? 2 : 0;
            Assert.Equal((segments + 1) * (sides + 1) + ends * (sides + 2), mesh.VertexCount);
            Assert.Equal((2 * segments + ends) * sides, mesh.Triangles.Length / 3);
            int index = 0;
            foreach (var (centre, face) in Faces(mesh, "ring"))
            {
                if (index < 2 * segments * sides)
                {
                    var radial = Vector3.Normalize(new Vector3(centre.X, 0, centre.Z));
                    Assert.True(Vector3.Dot(face, centre - major * radial) > 0);
                }
                else
                {
                    bool first = index < (2 * segments + 1) * sides;
                    double angle = (first ? start : start + arc) * Math.PI / 180;
                    var tangent = new Vector3(-(float)Math.Sin(angle), 0, (float)Math.Cos(angle));
                    Assert.True(Vector3.Dot(Vector3.Normalize(face), first ? -tangent : tangent) > 0.999f);
                }
                index++;
            }
            Assert.Equal(mesh.Triangles.Length / 3, index);
        }

        [Fact]
        public void BakedFacesAgreeWithAllThreeNormalsForEveryKind()
        {
            foreach (var kind in Kinds)
                Assert.NotEmpty(Faces(DecorMesh.Bake(SlimeDecor.For(kind)), kind.ToString()).ToArray());
        }

        [Theory]
        [InlineData(SlimeType.Casino, "TopHatCrown", 96)]
        [InlineData(SlimeType.Casino, "TopHatBand", 96)]
        [InlineData(SlimeType.Casino, "TopHatBrim", 96)]
        [InlineData(SlimeType.Equipment, "Visor", 48)]
        [InlineData(SlimeType.Lantern, "CageCap", 48)]
        [InlineData(SlimeType.Distraction, "BeaconBase", 48)]
        [InlineData(SlimeType.Lantern, "CageRingLow", 288)]
        [InlineData(SlimeType.Cooking, "PotHandleL", 192)]
        [InlineData(SlimeType.Forager, "BasketHandle", 204)]
        public void OnlyWideRoundPartsNeedMoreSegments(SlimeType kind, string name, int triangles)
        {
            var part = SlimeDecor.For(kind).Single(p => p.Name == name);
            Assert.Equal(triangles, DecorMesh.ForPart(part).Triangles.Length / 3);
        }

        [Fact]
        public void BakeMovesScalesAndRotatesLikeUnity()
        {
            var part = new DecorPart { Shape = DecorShape.Cube, Pos = new Vec3(1f, 2f, 3f), Scale = new Vec3(1f, 2f, 3f), Euler = new Vec3(0f, 90f, 0f) };
            var m = DecorMesh.Bake(new[] { part });
            float minX = 9, maxX = -9, minZ = 9, maxZ = -9;
            for (int i = 0; i < m.VertexCount; i++) { minX = Math.Min(minX, m.Positions[i * 3]); maxX = Math.Max(maxX, m.Positions[i * 3]); minZ = Math.Min(minZ, m.Positions[i * 3 + 2]); maxZ = Math.Max(maxZ, m.Positions[i * 3 + 2]); }
            // Turned 90 degrees about y, the z half size 3 lies along x.
            Assert.Equal(-2f, minX, 3); Assert.Equal(4f, maxX, 3);
            Assert.Equal(2f, minZ, 3); Assert.Equal(4f, maxZ, 3);
            // Unity: Euler(90,0,0) sends +z to -y.
            var r = DecorMesh.Rotate((0f, 0f, 1f), (90f, 0f, 0f));
            Assert.Equal(-1f, r.Y, 3);
        }

        [Fact]
        public void ContainsMatchesTheShape()
        {
            var ball = new DecorPart { Shape = DecorShape.Sphere, Pos = new Vec3(0f, 1f, 0f), Scale = new Vec3(0.5f, 0.2f, 0.5f) };
            Assert.True(ball.Contains(0f, 1.1f, 0f));
            Assert.False(ball.Contains(0f, 1.3f, 0f));
            var tilted = new DecorPart { Shape = DecorShape.Cube, Scale = new Vec3(1f, 0.1f, 0.1f), Euler = new Vec3(0f, 0f, 90f) };
            Assert.True(tilted.Contains(0f, 0.9f, 0f));
            Assert.False(tilted.Contains(0.9f, 0f, 0f));
        }

        [Fact]
        public void BakedMeshIndicesStayInRange()
        {
            foreach (var k in Kinds)
            {
                var m = DecorMesh.Bake(SlimeDecor.For(k));
                Assert.True(m.Triangles.All(t => t >= 0 && t < m.VertexCount));
                Assert.Equal(m.VertexCount * 3, m.Normals.Length);
                Assert.All(m.Positions, f => Assert.False(float.IsNaN(f)));
            }
        }
    }
}
