using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Smoker.Client;

/// <summary>dotnet run --project tools/art -- cigars OUT: every cigar and box as the client builds them (OBJ, Unity's axes) and
/// cigars.json, the sizes, places and texture layout cigar_art.py paints to and cigar_render.py draws from.</summary>
internal static class CigarDump
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string F(float x) => x.ToString("R", Inv);
    private static string V(CigaretteArt.V3 v) => $"[{F(v.X)}, {F(v.Y)}, {F(v.Z)}]";
    private static string A(IEnumerable<float> a) => "[" + string.Join(", ", a.Select(F)) + "]";

    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir);
        var cigars = CigarBoxDesign.All.Select(d => d.Cigar).Distinct().ToList();
        var json = new StringBuilder("{\n \"cigars\": {\n");
        json.Append(string.Join(",\n", cigars.Select(p =>
            $"  \"{p.Id}\": {{\"length\": {F(p.Length)}, \"radius\": {F(p.Radius)}, \"lip\": {F(p.LipDepth)}, \"cut\": {F(p.CutZ)}, \"cap\": {F(p.CapZ)}, " +
            $"\"medallion\": {F(p.MedallionHalf)}, \"wrapper\": {A(p.Wrapper)}, \"bandHalf\": {A(Enumerable.Range(0, 257).Select(i => CigarShape.BandHalfAt(p, (0.75f - i / 256f + 1f) % 1f)))}}}")));
        json.Append($"\n }},\n \"trim\": {{\"band\": {A(CigarShape.BandRect)}, \"foot\": {A(CigarShape.FootRect)}, \"cut\": {A(CigarShape.CutRect)}, \"cap\": {A(CigarShape.CapRect)}}},\n \"boxes\": {{\n");
        foreach (var p in cigars)
        {
            Obj(dir, $"cigar_{p.Id}", CigarShape.Build(p, false));
            Obj(dir, $"cigar_{p.Id}_cut", CigarShape.Build(p, true));
            Obj(dir, $"cigar_{p.Id}_box", CigarShape.Build(p, false, CigarShape.BoxSides, CigarShape.BoxRings));
        }

        // the foot of the robusto catching (CigarLight), for looking at: burnt end parts with their glow as the texture's u
        // (up to 100: lit; from there: the ash settling over it)
        foreach (var step in new[] { 0.06f, 0.14f, 0.24f, 0.36f, 0.5f, 0.65f, 0.8f, 0.92f, 1f, 1.2f, 1.4f, 1.6f, 1.8f, 2f })
        {
            var share = step;
            var light = share < 2f ? new CigarLight(Math.Min(1f, share), 0.75f, 611, Math.Max(0f, share - 1f)) : (CigarLight?)null;
            foreach (var (name, m) in new[] { ("char", CigaretteArt.BurnChar(0f, 611, null, true, light, true)), ("coal", CigaretteArt.BurnCoal(0f, 611, null, true, light, true)),
                                              ("ash", CigaretteArt.BurnAsh(0f, 0.45f, 0f, 0f, 611, 1, null, true, light, true)) })
            {
                for (var i = 0; i < m.Count; i++)
                {
                    m.Uvs[i * 2] = m.Glows.Count > 0 ? m.Glows[i] : 1f;
                }

                Obj(dir, $"lit_{(int)Math.Round(share * 100f):000}_{name}", m);
            }
        }

        var boxes = new List<string>();
        foreach (var d in CigarBoxDesign.All)
        {
            var body = CigarBoxShape.Body(d);
            var lid = CigarBoxShape.Lid(d);
            Obj(dir, $"box_{d.Id}_body", body);
            Obj(dir, $"box_{d.Id}_lid", lid);
            var b = new StringBuilder($"  \"{d.Id}\": {{\"finish\": \"{d.Finish}\", \"cigar\": \"{d.Cigar.Id}\", \"columns\": {d.Columns}, \"layers\": {d.Layers},\n" +
                $"   \"size\": [{F(d.Width)}, {F(d.Height)}, {F(d.Length)}], \"inner\": [{F(d.InnerWidth)}, {F(d.InnerLength)}], \"hinge\": {V(d.Hinge)}, \"open\": {F(d.LidOpen)}, \"sheet\": {CigarBoxDesign.SheetSize},\n");
            b.Append("   \"slots\": [" + string.Join(", ", Enumerable.Range(0, d.Capacity).Select(i => V(d.Slot(i)))) + "],\n");
            b.Append("   \"rolls\": " + A(Enumerable.Range(0, d.Capacity).Select(CigarBoxDesign.Roll)) + ",\n");
            b.Append("   \"extract\": [" + string.Join(", ", Enumerable.Range(0, 21).Select(i =>
            {
                var (at, tip) = d.Extract(d.Capacity - 1, i / 20f);
                return $"[{F(at.X)}, {F(at.Y)}, {F(at.Z)}, {F(tip)}]";
            })) + "],\n");
            b.Append("   \"points\": {" + string.Join(", ", d.Points().Select(p => $"\"{p.Name}\": {V(p.At)}")) + "},\n   \"sides\": {\n");
            b.Append(string.Join(",\n", d.Sides.Values.Select(s => $"    \"{s.Name}\": {{\"rect\": {A(s.Rect)}, \"size\": [{F(s.Width)}, {F(s.Height)}]}}")));
            b.Append("\n   }}");
            boxes.Add(b.ToString());
            var s0 = d.Sides["LidTop"];
            Console.WriteLine($"{d.Id}: {d.Width * 1000:0.0} x {d.Length * 1000:0.0} x {d.Height * 1000:0.0} mm shut, {body.Submeshes.Sum(x => x.Count) / 3 + lid.Submeshes.Sum(x => x.Count) / 3} triangles, " +
                              $"lid top {s0.Rect[2] * CigarBoxDesign.SheetSize / (s0.Width * 1000):0.0} px/mm");
        }

        json.Append(string.Join(",\n", boxes) + "\n }\n}\n");
        File.WriteAllText(Path.Combine(dir, "cigars.json"), json.ToString());
    }

    private static void Obj(string dir, string name, CigaretteArt.Mesh m)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < m.Count; i++)
        {
            sb.AppendLine(string.Format(Inv, "v {0} {1} {2}", m.Vertices[i * 3], m.Vertices[i * 3 + 1], m.Vertices[i * 3 + 2]));
            sb.AppendLine(string.Format(Inv, "vn {0} {1} {2}", m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]));
            sb.AppendLine(string.Format(Inv, "vt {0} {1}", m.Uvs[i * 2], m.Uvs[i * 2 + 1]));
        }

        for (var s = 0; s < m.Submeshes.Count; s++)
        {
            sb.AppendLine($"g sub{s}");
            for (var k = 0; k < m.Submeshes[s].Count; k += 3)
            {
                sb.AppendLine($"f {m.Submeshes[s][k] + 1} {m.Submeshes[s][k + 1] + 1} {m.Submeshes[s][k + 2] + 1}");
            }
        }

        File.WriteAllText(Path.Combine(dir, name + ".obj"), sb.ToString());
        Console.WriteLine($"{name}: {m.Submeshes.Sum(x => x.Count) / 3} triangles");
    }
}
