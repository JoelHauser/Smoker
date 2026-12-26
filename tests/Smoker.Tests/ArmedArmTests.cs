using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The arm behind the hand with the weapon up (ArmedGrip.Arm.cs).</summary>
    public class ArmedArmTests
    {
        // an M4's idle pose from the eye (m), the arm's bones, the lips' wrist
        private static readonly Vector3 Shoulder = new Vector3(-0.155f, -0.141f, 0.036f), Marker = new Vector3(-0.06f, -0.13f, 0.42f), Goal = new Vector3(-0.35f, -0.45f, 0.25f);
        private const float Upper = 0.297f, Fore = 0.251f;

        private static Quaternion Q(float x, float y, float z, float w)
        {
            var n = (float)System.Math.Sqrt(x * x + y * y + z * z + w * w);
            return new Quaternion(x / n, y / n, z / n, w / n);
        }

        private static void Near(Vector3 a, Vector3 b, float eps) =>
            Assert.True((a - b).magnitude < eps, $"({a.x}, {a.y}, {a.z}) is not ({b.x}, {b.y}, {b.z})");

        [Fact]
        public void AGoalSwingsTheElbowAsFarAsAsked()
        {
            foreach (var wrist in new[] { Marker, new Vector3(-0.09f, -0.12f, 0.09f), new Vector3(-0.1f, -0.1f, 0.25f) })
            {
                for (var deg = -170f; deg <= 170f; deg += 20f)
                {
                    var goal = ArmedGrip.GoalFor(Shoulder, wrist, ArmedGrip.Hang, deg);
                    Assert.Equal(deg, ArmedGrip.SwingOf(Shoulder, wrist, goal, ArmedGrip.Hang), 1);
                }
            }
        }

        [Fact]
        public void OnTheWeaponTheElbowIsWhereTheGameHasIt()
        {
            var own = ArmedGrip.SwingOf(Shoulder, Marker, Goal, ArmedGrip.Hang);
            for (var g = 0; g < 5; g++)
            {
                Assert.Equal(0f, ArmedGrip.ArmShare(0f));
                Assert.Equal(own, ArmedGrip.Swing(g, own, 0f, 1f));
                var ours = ArmedGrip.ElbowFor(Shoulder, Marker, Upper, Fore, ArmedGrip.GoalFor(Shoulder, Marker, ArmedGrip.Hang, own));
                Near(ours, ArmedGrip.ElbowFor(Shoulder, Marker, Upper, Fore, Goal), 1e-3f);
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void TheElbowNeverFlipsNorStandsInFrontOfTheEye(int g)
        {
            // there and back at 60 fps, by way of the lips and held out; other shoulders and goals too, one of them past the line to the lips
            foreach (var by in new[] { Vector3.zero, new Vector3(0.03f, 0.02f, 0.03f), new Vector3(-0.03f, -0.03f, -0.04f) })
            {
                foreach (var goal in new[] { Goal, new Vector3(-0.15f, -0.35f, 0.4f), new Vector3(-0.4f, -0.2f, 0.2f) })
                {
                    var shoulder = Shoulder + by;
                    var own = ArmedGrip.SwingOf(shoulder, Marker, goal, ArmedGrip.Hang);
                    var lips = new Vector3(-0.09f, -0.125f, 0.04f);
                    var last = Vector3.zero;
                    var first = true;
                    void At(float w, float away)
                    {
                        var wrist = Vector3.Lerp(Marker, lips + ArmedGrip.OutAt[g] * away, w) + ArmedGrip.Detour(g, w, Quaternion.identity, Vector3.up);
                        var root = shoulder + ArmedGrip.Root * ArmedGrip.ArmShare(w);
                        var elbow = ArmedGrip.ElbowFor(root, wrist, Upper, Fore,
                            ArmedGrip.GoalFor(root, wrist, ArmedGrip.Hang, ArmedGrip.Swing(g, own, w, away)));
                        Assert.True(first || (elbow - last).magnitude < 0.06f, $"hold {g}: {(elbow - last).magnitude * 1000f:0} mm in one frame at {w:0.00}/{away:0.00}");
                        if (w > 0.8f)
                        {
                            Assert.True(elbow.y < -0.2f, $"hold {g}: the elbow {elbow.y * 100f:0} cm from the eye's height at {w:0.00}/{away:0.00}");
                        }

                        last = elbow;
                        first = false;
                    }

                    for (var i = 0; i <= 49; i++)
                    {
                        ArmedGrip.ReachAt(i / 49f, out var w, out _, out _, out _);
                        At(w, 0f);
                    }

                    for (var i = 0; i <= 72; i++)
                    {
                        At(1f, i <= 36 ? HumanEase.Leave(i / 36f) : HumanEase.Leave((72 - i) / 36f));
                    }

                    for (var i = 0; i <= 40; i++)
                    {
                        ArmedGrip.HomeAt(i / 40f, out var w, out _, out _, out _);
                        At(w, 0f);
                    }
                }
            }
        }

        [Fact]
        public void AFoldedHandIsStraightenedAboutWhatItHolds()
        {
            var knuckle = new Vector3(-1f, 0f, 0f);
            var held = new Vector3(-0.1f, -0.02f, 0.03f);
            var root = Shoulder + ArmedGrip.Root;
            var turnedOne = false;
            foreach (var palm in new[] { Q(0.1f, 0.8f, 0.5f, 0.2f), Q(-0.6f, 0.2f, 0.1f, 0.7f), Q(0.2f, 0.3f, -0.4f, 0.6f), Quaternion.identity })
            {
                var wrist = new Vector3(-0.1f, -0.12f, 0.2f);
                var point = wrist + palm * held;
                float Fold(Vector3 at, Quaternion hand) => ArmedGrip.FoldOf(ArmedGrip.ElbowFor(root, at, Upper, Fore,
                    ArmedGrip.GoalFor(root, at, ArmedGrip.Hang, 20f)), at, hand, knuckle);

                var w = wrist;
                var q = palm;
                ArmedGrip.Straighten(root, Upper, Fore, ArmedGrip.Hang, 20f, knuckle, held, 40f, 0f, ref w, ref q);
                Near(w, wrist, 1e-6f);
                Near(q * knuckle, palm * knuckle, 1e-6f);

                var was = Fold(wrist, palm);
                ArmedGrip.Straighten(root, Upper, Fore, ArmedGrip.Hang, 20f, knuckle, held, 40f, 1f, ref w, ref q);
                Near(w + q * held, point, 1e-4f);
                if (was <= 40f)
                {
                    Near(q * knuckle, palm * knuckle, 1e-4f);
                }
                else
                {
                    turnedOne = true;
                    Assert.True(Fold(w, q) < 55f, $"folded {was:0} deg, still {Fold(w, q):0}");
                }
            }

            Assert.True(turnedOne);
        }

        [Fact]
        public void AWristNearerThanTheBonesFoldStillHasAnElbow()
        {
            foreach (var len in new[] { 0.001f, 0.02f, 0.045f, 0.05f })
            {
                var elbow = ArmedGrip.ElbowFor(Shoulder, Shoulder + new Vector3(0f, 0f, len), Upper, Fore, Goal);
                Assert.Equal(Upper, (elbow - Shoulder).magnitude, 3);
            }
        }

        [Fact]
        public void ATossPushesTheWayTheHandIsTurned()
        {
            var toss = ArmedToss.All[0];
            var arm = new Vector3(0.02f, 0.05f, 0.08f);
            for (var g = 0; g < 3; g++)
            {
                Near(toss.LaunchVelocity(arm, g, Quaternion.identity), toss.LaunchVelocity(arm, g), 1e-5f);
                var still = toss.LaunchVelocity(arm, g) - toss.LaunchVelocity(arm, g, Q(0.2f, 0.1f, 0f, 0.9f));
                Assert.True(still.magnitude > 1e-3f);
            }
        }
    }
}
