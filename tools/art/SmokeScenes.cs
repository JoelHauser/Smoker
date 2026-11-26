using System;
using System.Collections.Generic;
using System.IO;
using Smoker.Client;

/// <summary>`dotnet run -c Release --project tools/art -- smoke OUT`: runs the game's own smoke code (SmokeSim.cs:
/// TipPlume, BreathCloud) through scripted scenes at 60 fps and dumps every frame's particles for
/// tools/art/smokeview.py. Frame = the first-person camera's at the start (x right, y up, z forward, metres); the
/// camera may move (walking). The Unity side adds only the light tint and the near-eye fade (done here too).
/// Offline only: the game's renderer, lighting, HDR and post-processing are not reproduced.</summary>
internal static class SmokeScenes
{
    private const float Dt = 1f / 60f;
    private static readonly V3 Mouth = new V3(0f, -0.058f, 0.084f + 0.02f);    // SmokeEvents.DefaultMouth + ExhaleFx's 2 cm
    private static readonly V3 Rest = new V3(0.075f, -0.17f, 0.33f);           // a held cigarette's tip, lower right

    private sealed class Dump
    {
        private readonly BinaryWriter _w;
        public Dump(string path) => _w = new BinaryWriter(File.Create(path));

        public void Frame(float t, V3 cam, V3 tip, IList<(SmokeParticles sim, Func<int, int> kind)> sims)
        {
            var n = 0;
            foreach (var (sim, _) in sims)
            {
                n += sim.Count;
            }

            _w.Write(t);
            _w.Write(cam.X); _w.Write(cam.Y); _w.Write(cam.Z);
            _w.Write(tip.X); _w.Write(tip.Y); _w.Write(tip.Z);
            _w.Write((float)n);
            foreach (var (sim, kind) in sims)
            {
                for (var i = 0; i < sim.Count; i++)
                {
                    _w.Write((float)kind(i));
                    _w.Write(sim.Pos[i].X); _w.Write(sim.Pos[i].Y); _w.Write(sim.Pos[i].Z);
                    _w.Write(sim.Draw[i].X); _w.Write(sim.Draw[i].Y); _w.Write(sim.Draw[i].Z);
                    _w.Write(sim.Size[i]);
                    _w.Write(sim.Alpha[i]);
                    _w.Write(sim.Shade[i]);
                    _w.Write(sim.Rot[i]);
                    _w.Write((float)(sim.Seed[i] % 4));
                    _w.Write(sim.Age[i]);
                }
            }
        }

        public void Close() => _w.Dispose();
    }

    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir);
        Tip(dir, "tip_still", 7f, t => Rest, t => 1f);
        // the hand sways side to side and up: the smoke already out must stay where it was made
        Tip(dir, "tip_moving", 7f, t => Rest + new V3(0.09f * (float)Math.Sin(t * 2.4f), 0.03f * (float)Math.Sin(t * 1.3f), 0f), t => 1f);
        // a drag: at the lips (no smoke), back down to rest over 0.6 s, a thicker stream for 1.2 s
        Tip(dir, "tip_afterdrag", 6f, t =>
        {
            var lips = new V3(0.01f, -0.07f, 0.13f);
            var u = Math.Max(0f, Math.Min(1f, (t - 1f) / 0.6f));
            u = u * u * (3f - 2f * u);
            return V3.Lerp(lips, Rest, u);
        }, t => t < 1f ? 0f : t < 2.2f ? 1.69f : 1f);
        Breath(dir, "exhale_full", 4.5f, 1f, 0f);
        Breath(dir, "exhale_puff", 3.5f, 0.3f, 0f);
        Breath(dir, "exhale_walk", 4.5f, 1f, 1.4f);
        Console.WriteLine($"smoke scenes in {dir}");
    }

    private static void Tip(string dir, string name, float length, Func<float, V3> path, Func<float, float> strength)
    {
        var plume = new TipPlume(12345);
        var dump = new Dump(Path.Combine(dir, name + ".bin"));
        var sims = new List<(SmokeParticles, Func<int, int>)> { (plume, i => 0) };
        var last = path(0f);
        var maxCount = 0;
        for (var f = 0; f * Dt < length; f++)
        {
            var t = f * Dt;
            var tip = path(t);
            var vel = (tip - last) * (1f / Dt);
            last = tip;
            plume.Emit(tip, vel, Dt, strength(t));
            plume.Step(Dt);
            plume.FadeNear(V3.Zero);
            maxCount = Math.Max(maxCount, plume.Count);
            dump.Frame(t, V3.Zero, tip, sims);
        }

        dump.Close();
        Console.WriteLine($"{name}: peak {maxCount} particles");
    }

    private static void Breath(string dir, string name, float length, float strength, float walk)
    {
        var cloud = new BreathCloud(777);
        var dump = new Dump(Path.Combine(dir, name + ".bin"));
        var sims = new List<(SmokeParticles, Func<int, int>)> { (cloud, i => cloud.IsWisp(i) ? 2 : 1) };
        // 10 degrees down from straight ahead, as ExhaleFx aims it
        var forward = new V3(0f, -(float)Math.Sin(10 * Math.PI / 180), (float)Math.Cos(10 * Math.PI / 180));
        var right = new V3(1f, 0f, 0f);
        var maxCount = 0;
        for (var f = 0; f * Dt < length; f++)
        {
            var t = f * Dt;
            if (f == 6)
            {
                cloud.Breathe(strength);
            }

            var cam = new V3(0f, 0f, walk * t);
            cloud.Update(Dt, cam + Mouth, forward, right, new V3(0f, 0f, walk));
            cloud.FadeNear(cam);
            maxCount = Math.Max(maxCount, cloud.Count);
            dump.Frame(t, cam, cam + Rest, sims);
        }

        dump.Close();
        Console.WriteLine($"{name}: peak {maxCount} particles");
    }
}
