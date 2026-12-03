using System;
using System.Collections.Generic;
using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    public class CigaretteFlightTests
    {
        /// <summary>Endless planes, seen from their front (as Unity's raycasts are).</summary>
        private sealed class Planes : CigaretteFlight.ICast
        {
            public readonly List<(Vector3 at, Vector3 n)> All = new();

            public bool Line(Vector3 from, Vector3 to, out Vector3 point, out Vector3 normal)
            {
                point = normal = Vector3.zero;
                var best = 2f;
                foreach (var (at, n) in All)
                {
                    float a = Vector3.Dot(from - at, n), b = Vector3.Dot(to - at, n);
                    if (a >= 0f && b < 0f && a / (a - b) < best)
                    {
                        best = a / (a - b);
                        point = from + (to - from) * best;
                        normal = n;
                    }
                }

                return best <= 1f;
            }
        }

        private static float Len(Vector3 v) => (float)Math.Sqrt(v.sqrMagnitude);
        private static Vector3 Unit(Vector3 v) => v * (1f / Len(v));
        private static Quaternion Tilt(Vector3 axis, float deg) => CigaretteFlight.Turned(new Quaternion(0f, 0f, 0f, 1f), Unit(axis) * (deg * Mathf.Deg2Rad), 1f);

        private static Planes Ground(Vector3 n)
        {
            var p = new Planes();
            p.All.Add((Vector3.zero, Unit(n)));
            return p;
        }

        private static CigaretteFlight Throw(float length = 0.0825f, Vector3? v = null, Vector3? spin = null, Quaternion? q = null, float height = 1.3f) =>
            new(new Vector3(0f, height, 0f), q ?? Tilt(new Vector3(1f, 0.3f, 0f), -70f), length, v ?? new Vector3(0.2f, 1.1f, 2.2f), spin ?? new Vector3(600f, -40f, 150f));

        private static float Run(CigaretteFlight f, CigaretteFlight.ICast w, float dt, float most = 8f, Action each = null)
        {
            var t = 0f;
            while (t < most && !f.Resting)
            {
                f.Advance(dt, w);
                t += dt;
                each?.Invoke();
            }

            return t;
        }

        private static float Low(CigaretteFlight f, float half, Vector3 at, Vector3 n)
        {
            var axis = f.Rotation * Vector3.forward;
            return Math.Min(Vector3.Dot(f.Centre + axis * half - at, n), Vector3.Dot(f.Centre - axis * half - at, n));
        }

        [Theory]
        [InlineData(0.0825f)]
        [InlineData(0.060f)]
        [InlineData(0.046f)]
        public void LandsAndLiesFlatOnTheGround(float length)
        {
            var w = Ground(Vector3.up);
            foreach (var kind in new[] { new Vector3(0.2f, 1.1f, 2.2f), new Vector3(0.2f, 1.7f, 0.7f), new Vector3(2.3f, 0.7f, 1f), Vector3.zero })
            {
                for (var deg = 0; deg < 360; deg += 30)
                {
                    var f = Throw(length, kind, new Vector3(500f, deg, 200f), Tilt(new Vector3(1f, 0.4f, 0.2f), deg));
                    var t = Run(f, w, 1f / 60f, 8f, () => Assert.True(Low(f, length / 2f, Vector3.zero, Vector3.up) > -0.004f, $"through the floor {Low(f, length / 2f, Vector3.zero, Vector3.up)}"));
                    Assert.True(f.Resting && t < 4.2f, $"still moving: {length} {kind} {deg} {t}");
                    var axis = f.Rotation * Vector3.forward;
                    Assert.True(Math.Abs(axis.y) < 0.12f, $"stands at {axis.y} ({length} {kind} {deg})");
                    Assert.InRange(f.Centre.y, 0.002f, 0.008f);
                }
            }
        }

        [Fact]
        public void LiesOnASlope()
        {
            var n = Unit(new Vector3(0.35f, 1f, 0.2f));
            var w = Ground(n);
            var f = Throw();
            Run(f, w, 1f / 60f);
            Assert.True(f.Resting);
            Assert.True(Math.Abs(Vector3.Dot(f.Rotation * Vector3.forward, n)) < 0.12f);
            Assert.InRange(Vector3.Dot(f.Centre, n), 0.002f, 0.008f);
        }

        [Theory]
        [InlineData(1f / 15f)]
        [InlineData(1f / 30f)]
        [InlineData(1f / 144f)]
        public void NeverGoesThroughANearbyWall(float dt)
        {
            foreach (var far in new[] { 0.02f, 0.06f, 0.3f, 1f })
            {
                var w = Ground(Vector3.up);
                var wall = new Vector3(0f, 0f, far);
                w.All.Add((wall, new Vector3(0f, 0f, -1f)));
                var f = Throw(v: new Vector3(0f, 0.5f, 6f));
                Run(f, w, dt, 8f, () => Assert.True(f.Centre.z < far, $"through the wall at {far}"));
                Assert.True(f.Resting);
                Assert.True(Low(f, 0.041f, wall, new Vector3(0f, 0f, -1f)) > -0.004f);
            }
        }

        [Fact]
        public void FliesTheSameAtAnyFrameRate()
        {
            var w = new Planes();
            var all = new List<Vector3>();
            foreach (var fps in new[] { 20, 30, 60, 144, 240 })
            {
                var f = Throw();
                for (var i = 0; i < fps / 2; i++)
                {
                    f.Advance(1f / fps, w);
                }

                f.Drawn(out var c, out _);
                all.Add(c);
            }

            foreach (var c in all)
            {
                Assert.True(Len(c - all[0]) < 0.03f, $"{Len(c - all[0])}");
            }
        }

        [Fact]
        public void StartsFromWhereItWasAndStaysRestrained()
        {
            var f = Throw(spin: new Vector3(90000f, 0f, 0f), v: new Vector3(0f, 0f, 400f));
            f.Drawn(out var c, out var q);
            Assert.Equal(1.3f, c.y, 5);
            Assert.True(Len(f.Velocity) <= 8.001f);
            Assert.True(Len(f.Spin) <= 1500.1f * Mathf.Deg2Rad);
            var bad = Throw(v: new Vector3(float.NaN, 0f, 0f));
            Assert.Equal(0f, Len(bad.Velocity));
        }

        [Fact]
        public void BouncesLittleAndDoesNotRollOn()
        {
            var w = Ground(Vector3.up);
            var f = Throw();
            var touched = Vector3.zero;
            var top = 0f;
            Run(f, w, 1f / 60f, 8f, () =>
            {
                if (f.Touched && touched == Vector3.zero)
                {
                    touched = f.Centre;
                }

                if (f.Touched)
                {
                    top = Math.Max(top, f.Centre.y);
                }
            });
            Assert.True(top < 0.35f, $"bounced {top}");
            Assert.True(Len(f.Centre - touched) < 0.9f, $"went on {Len(f.Centre - touched)}");
        }

        [Fact]
        public void TheLaunchIsReadWhole()
        {
            var l = DiscardLaunch.Parse("v=-0.230,-0.668,0.781;w=428.1,-45.8,165;push=-0.1,0.75,1.5;spin=260,0,0");
            Assert.NotNull(l);
            var v = l.Velocity(0.9f, 1f, Vector3.zero);
            Assert.Equal(-0.23f * 0.9f - 0.1f, v.x, 4);
            Assert.Equal(0.781f * 0.9f + 1.5f, v.z, 4);
            // the hand's part follows the pace and the squash, the fingers' doesn't
            Assert.Equal(0.781f * 0.5f + 1.5f, l.Velocity(0.5f, 1f, Vector3.zero).z, 4);
            Assert.Equal(428.1f * 0.9f + 260f, l.SpinAt(0.9f).x, 2);
            Assert.Null(DiscardLaunch.Parse(""));
            Assert.Null(DiscardLaunch.Parse(null));
            Assert.Null(DiscardLaunch.Parse("v=1,2,3"));
            Assert.Null(DiscardLaunch.Parse("v=1,2,x;w=0,0,0;push=0,0,0;spin=0,0,0"));
            Assert.Null(DiscardLaunch.Parse("v=NaN,2,1;w=0,0,0;push=0,0,0;spin=0,0,0"));
        }
    }
}
