using System.Collections.Generic;
using System.Linq;
using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    public class ArmedGripTests
    {
        private static readonly Vector3 Dir = new Vector3(-0.55f, -0.10f, 0.83f) * (1f / (float)System.Math.Sqrt(0.55 * 0.55 + 0.01 + 0.83 * 0.83));
        private static readonly Vector3 Grip = new Vector3(-0.043f, -0.061f, 0.103f);

        private static Quaternion Q(float x, float y, float z, float w)
        {
            var n = (float)System.Math.Sqrt(x * x + y * y + z * z + w * w);
            return new Quaternion(x / n, y / n, z / n, w / n);
        }

        private static void Near(Vector3 a, Vector3 b, float eps = 1e-4f) =>
            Assert.True((a - b).magnitude < eps, $"({a.x}, {a.y}, {a.z}) is not ({b.x}, {b.y}, {b.z})");

        [Theory]
        [InlineData(0, 0.79f)]
        [InlineData(1, 0.79f)]
        [InlineData(2, 0.79f)]
        [InlineData(0, 0.65f)]
        [InlineData(1, 0.65f)]
        [InlineData(2, 1f)]
        [InlineData(3, 0.79f)]
        [InlineData(4, 0.79f)]
        [InlineData(3, 0.65f)]
        [InlineData(4, 1f)]
        public void TheDrawnHandHoldsTheCigaretteWhereTheLipsDo(int g, float k)
        {
            // the IK's palm, squashed as the game then draws it, has the grip point and the shaft exactly on the cigarette's,
            // whichever way the player looks
            foreach (var head in new[] { Quaternion.identity, Q(0.1f, 0.6f, -0.2f, 0.7f) })
            {
                var axis = head * (new Vector3(0.05f, -0.12f, 1f) * (1f / (float)System.Math.Sqrt(0.0025 + 0.0144 + 1)));
                ArmedGrip.PalmFor(g, head * Grip, head * Dir, head, axis, k, out var pos, out var rot);
                Near(ArmedGrip.Squash(pos + rot * ArmedGrip.GripPoint(g), axis, k), head * Grip);
                var shaft = ArmedGrip.Squash(rot * ArmedGrip.ShaftIn(g), axis, k);
                Near(shaft * (1f / shaft.magnitude), head * Dir, 2e-3f);
            }
        }

        [Fact]
        public void SquashAndUnsquashUndoEachOther()
        {
            var axis = new Vector3(0f, 0.6f, 0.8f);
            var v = new Vector3(0.1f, -0.2f, 0.3f);
            Near(ArmedGrip.Unsquash(ArmedGrip.Squash(v, axis, 0.79f), axis, 0.79f), v);
        }

        [Fact]
        public void TheDetourStartsAndEndsOnTheWay()
        {
            Near(ArmedGrip.Detour(0, 0f, Quaternion.identity, Vector3.up), Vector3.zero);
            Near(ArmedGrip.Detour(0, 1f, Quaternion.identity, Vector3.up), Vector3.zero);
            Assert.Equal(0f, ArmedGrip.Turn(0f));
            Assert.Equal(1f, ArmedGrip.Turn(1f));
            // off the weapon first: it has lifted before it is a tenth of the way
            Assert.True(ArmedGrip.Detour(0, 0.08f, Quaternion.identity, Vector3.up).y > 0.02f);
        }

        [Fact]
        public void EveryFingerRotationIsARotation()
        {
            for (var g = 0; g < Holds; g++)
            for (var d = 0; d < 5; d++)
            for (var j = 0; j < 3; j++)
            {
                foreach (var q in new[] { ArmedGrip.Fingers[g, d, j], ArmedGrip.Off[g, d, j] })
                {
                    Assert.InRange(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w, 0.999f, 1.001f);
                }
            }
        }

        private const int Holds = 5;            // V, pinch, cupped, robusto, panetela

        [Fact]
        public void EveryHoldHasItsWayThere()
        {
            Assert.Equal(Holds, ArmedGrip.Fingers.GetLength(0));
            Assert.Equal(Holds, ArmedGrip.Off.GetLength(0));
            foreach (var a in new[] { ArmedGrip.Approach, ArmedGrip.LookAt, ArmedGrip.OutAt })
            {
                Assert.Equal(Holds, a.Length);
            }

            Assert.Equal(Holds, ArmedGrip.Relaxed.Length);
            foreach (var a in new[] { ArmedGrip.LookTurn, ArmedGrip.OutTurn })
            {
                Assert.Equal(Holds, a.Length);
                Assert.All(a, q => Assert.InRange(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w, 0.999f, 1.001f));
            }

            // (out in front of the mouth, never back into the face)
            Assert.All(ArmedGrip.LookAt, v => Assert.True(v.z > 0.09f));
            Assert.All(ArmedGrip.OutAt, v => Assert.True(v.z > 0.09f));
        }

        [Fact]
        public void ACigarHasItsOwnHoldWhateverTheGrip()
        {
            for (var grip = 0; grip < SessionGrip.Count; grip++)
            {
                Assert.Equal(grip, ArmedGrip.For(SmokableProfile.Cigarette, grip));
                Assert.Equal(3, ArmedGrip.For(SmokableProfile.Robusto, grip));
                Assert.Equal(4, ArmedGrip.For(SmokableProfile.Panetela, grip));
            }

            Assert.Equal(25f, ArmedSmoke.ExtraFor(SmokableProfile.Cigarette));
            Assert.Null(CigarSmoke.BoxOf(SmokableProfile.Cigarette));
            Assert.Same(CigarBoxDesign.Gavan, CigarSmoke.BoxOf(SmokableProfile.Robusto));
            Assert.Same(CigarBoxDesign.Dozor, CigarSmoke.BoxOf(SmokableProfile.Panetela));
        }

        private static readonly string[] CigarLights = { "", "_low", "_dozor", "_port", "_port_low" };

        /// <summary>Every box and layer is lit with whichever lighter is carried, golden or not, by the clip author_cigar.py names so.</summary>
        [Fact]
        public void ACigarIsLitWithTheLighterCarried()
        {
            var bundle = new HashSet<string>(CigarLights.SelectMany(b => new[] { "", "_zibbo", "_surv" }.SelectMany(t => new[] { "", "_gold" }.Select(g => "smoker_cigar_start" + b + t + g))));
            foreach (var (box, left, name) in new[]
                     {
                         (CigarBoxDesign.Gavan, 10, ""), (CigarBoxDesign.Gavan, 1, "_low"), (CigarBoxDesign.Dozor, 5, "_dozor"),
                         (CigarBoxDesign.Dozor, 1, "_dozor"), (CigarBoxDesign.Port, 20, "_port"), (CigarBoxDesign.Port, 3, "_port_low"),
                     })
            {
                foreach (var (tool, with) in new[] { (Tool.Disposable, ""), (Tool.Zibbo, "_zibbo"), (Tool.GoldZibbo, "_zibbo"), (Tool.SurvL, "_surv") })
                {
                    Assert.Equal("smoker_cigar_start" + name + with, CigarSmoke.LightClip(box, left, false, tool, bundle.Contains));
                    Assert.Equal("smoker_cigar_start" + name + with + "_gold", CigarSmoke.LightClip(box, left, true, tool, bundle.Contains));
                    Assert.True(CigarSmoke.LightsWith(box, left, tool, bundle.Contains));
                }
            }
        }

        /// <summary>A bundle from before these light-ups, or one missing a clip: the disposable's, which every bundle has.</summary>
        [Fact]
        public void ALightUpTheBundleLacksIsTheDisposables()
        {
            var old = new HashSet<string>(CigarLights.SelectMany(b => new[] { "smoker_cigar_start" + b, "smoker_cigar_start" + b + "_gold" }));
            foreach (var tool in new[] { Tool.Zibbo, Tool.GoldZibbo, Tool.SurvL })
            {
                Assert.Equal("smoker_cigar_start_low", CigarSmoke.LightClip(CigarBoxDesign.Gavan, 1, false, tool, old.Contains));
                Assert.Equal("smoker_cigar_start_dozor_gold", CigarSmoke.LightClip(CigarBoxDesign.Dozor, 5, true, tool, old.Contains));
                Assert.False(CigarSmoke.LightsWith(CigarBoxDesign.Port, 20, tool, old.Contains));
            }

            Assert.True(CigarSmoke.LightsWith(CigarBoxDesign.Port, 20, Tool.Disposable, old.Contains));
        }

        [Fact]
        public void TheUseOutlastsACigarsLightUp()
        {
            // (13.46 s: cigar.py T_HANDOFF; the use must still be running then at any pace)
            foreach (var pace in new[] { 0.6f, 0.9f, 1.2f })
            {
                Assert.True(ArmedSmoke.PlannedUseSeconds(pace, 13.46f) > 13.46f / pace + 1f);
                Assert.Equal(ArmedSmoke.PlannedUseSeconds(pace), ArmedSmoke.PlannedUseSeconds(pace, -1f));
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void TheTurnToTheMouthStartsAndEndsOnItsPosesAndNeverJumps(int g)
        {
            // a weapon's grip and one a hair off it, half a turn from the mouth: the same way round for both
            var mouth = Q(0.3f, -0.5f, 0.8f, -0.1f);
            foreach (var live in new[] { Q(0.1f, 0.8f, 0.5f, 0.2f), Q(-0.6f, 0.2f, 0.1f, 0.7f) })
            {
                Assert.True(Same(ArmedGrip.Turned(g, live, mouth, Quaternion.identity, 0f), live));
                Assert.True(Same(ArmedGrip.Turned(g, live, mouth, Quaternion.identity, 1f), mouth));
                var last = live;
                for (var i = 1; i <= 200; i++)
                {
                    var q = ArmedGrip.Turned(g, live, mouth, Quaternion.identity, i / 200f);
                    Assert.True(Degrees(q, last) < 4f, $"{Degrees(q, last)} deg in one step at {i}");
                    last = q;
                }
            }
        }

        private static float Degrees(Quaternion a, Quaternion b) =>
            2f * (float)(System.Math.Acos(System.Math.Min(1.0, System.Math.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w))) * 180.0 / System.Math.PI);

        private static bool Same(Quaternion a, Quaternion b) => Degrees(a, b) < 0.2f;
    }
}
