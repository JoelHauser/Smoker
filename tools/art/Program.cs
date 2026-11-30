using System;
using System.Globalization;
using System.IO;
using System.Text;
using Smoker.Client;

internal static class Program
{
    private static void Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "smoke")
        {
            SmokeScenes.Run(args[1]);
            return;
        }

        var dir = args.Length > 0 ? args[0] : "art-out";
        Directory.CreateDirectory(dir);
        void Tex(string name, CigaretteArt.Image img)
        {
            File.WriteAllBytes(Path.Combine(dir, $"{name}_{img.Width}x{img.Height}.rgba"), img.Rgba);
        }

        Tex("paper", CigaretteArt.Paper());
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Tex("paper_gold_normal", CigaretteArt.GoldPaperNormal());
        Console.WriteLine($"gold surface + normal map {sw.ElapsedMilliseconds} ms");
        Tex("paper_gold", CigaretteArt.GoldPaper(false));
        Tex("paper_gold_game", CigaretteArt.GoldPaper(true));
        Console.WriteLine($"all gold paper maps {sw.ElapsedMilliseconds} ms");
        Tex("filter_gold", CigaretteArt.GoldFilter(false));
        Tex("filter_gold_game", CigaretteArt.GoldFilter(true));
        Tex("filter", CigaretteArt.Filter());
        Tex("filter_end", CigaretteArt.FilterEnd());
        Tex("scorch", CigaretteArt.Scorch());
        Tex("ash", CigaretteArt.Ash());
        Tex("ash_glow", CigaretteArt.AshGlow());
        Tex("ember", CigaretteArt.Ember());
        Tex("ember_glow", CigaretteArt.EmberGlow());
        Tex("tobacco", CigaretteArt.Tobacco());
        Tex("smoke", CigaretteArt.Smoke());
        Tex("puff_sheet", CigaretteArt.PuffSheet());
        Tex("flame", CigaretteArt.Flame());
        Tex("spark", CigaretteArt.Spark());
        Tex("hood", CigaretteArt.Hood());
        Tex("wheel", CigaretteArt.Wheel());
        Tex("plastic", CigaretteArt.Plastic());

        void Obj(string name, CigaretteArt.Mesh m)
        {
            var sb = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            for (var i = 0; i < m.Count; i++)
            {
                sb.AppendLine(string.Format(inv, "v {0} {1} {2}", m.Vertices[i * 3], m.Vertices[i * 3 + 1], m.Vertices[i * 3 + 2]));
                sb.AppendLine(string.Format(inv, "vn {0} {1} {2}", m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]));
                sb.AppendLine(string.Format(inv, "vt {0} {1}", m.Uvs[i * 2], m.Uvs[i * 2 + 1]));
            }

            for (var s = 0; s < m.Submeshes.Count; s++)
            {
                sb.AppendLine($"g sub{s}");
                var l = m.Submeshes[s];
                for (var k = 0; k < l.Count; k += 3)
                {
                    sb.AppendLine($"f {l[k] + 1} {l[k + 1] + 1} {l[k + 2] + 1}");
                }
            }

            File.WriteAllText(Path.Combine(dir, name + ".obj"), sb.ToString());
        }

        Obj("paper", CigaretteArt.Cylinder(0.0039f, 0.049f));
        for (var v = 0; v < CigaretteArt.AshVariants; v++)
        {
            Obj(v == 0 ? "ash" : $"ash{v}", CigaretteArt.AshColumn(v));
        }
        Obj("ember", CigaretteArt.EmberRing());
        // the opening pack as the game draws it (hollow: walls, floor, cut edges, collar), for previews
        var box = PackLayout.Box(-PackLayout.HalfWidth, PackLayout.HalfWidth, 0f, PackLayout.Thickness, -PackLayout.HalfHeight, PackLayout.HalfHeight);
        var pack = PackShape.FromVertices(box.Vertices, box.Normals, box.Uvs).Value;
        Obj("pack_body", PackShape.Body(pack.Box, pack.Faces));
        Obj("pack_lid", PackShape.Lid(pack.Box, pack.Faces));
        Obj("tobacco", CigaretteArt.Disc(0.00385f));
        Obj("filter_end", CigaretteArt.Cylinder(0.0039f, 0.004f, cap0: true, capUv: new[] { 0.75f, 0f, 0.25f, 1f }, u1: 0.75f));
        Obj("lighter", CigaretteArt.LighterBody());
        Obj("wheel", CigaretteArt.LighterWheel());
        Obj("flame", CigaretteArt.FlameCard(0.012f, 0.03f));

        // brands (tipping, filter end) and the ignition tools' textures and parts
        foreach (Brand b in Enum.GetValues(typeof(Brand)))
        {
            Tex("filter_" + b.ToString().ToLowerInvariant(), CigaretteArt.FilterFor(b));
            Tex("paper_" + b.ToString().ToLowerInvariant(), CigaretteArt.PaperFor(b));
            Tex("tobacco_" + b.ToString().ToLowerInvariant(), CigaretteArt.TobaccoFor(b));
            Tex("filter_end_" + b.ToString().ToLowerInvariant(), CigaretteArt.FilterEndFor(b));
        }

        // what handling leaves on one (CigaretteArt.Wear.cs), over each variant's own print
        for (var v = 0; v < CigaretteArt.WearVariants; v++)
        {
            var paper = CigaretteArt.PaperFor(Brand.Malboro);
            CigaretteArt.LayWear(paper.Rgba, paper.Width, paper.Height, CigaretteArt.Wear(v, false));
            Tex("worn_paper_" + v, paper);
            var tip = CigaretteArt.FilterFor(Brand.Malboro);
            CigaretteArt.LayWear(tip.Rgba, tip.Width, tip.Height, CigaretteArt.Wear(v, true));
            Tex("worn_filter_" + v, tip);
            Tex("worn_normal_" + v, CigaretteArt.WearNormal(v, false));
            Tex("worn_filter_normal_" + v, CigaretteArt.WearNormal(v, true));
        }

        Tex("brushed", CigaretteArt.Brushed());
        Tex("chimney", CigaretteArt.Chimney());
        Tex("case", CigaretteArt.Case());
        Tex("match_label", CigaretteArt.MatchLabel());
        Tex("striker", CigaretteArt.Striker());
        Tex("cardboard", CigaretteArt.Cardboard());
        Tex("tray_matches", CigaretteArt.TrayMatches());
        Tex("wood", CigaretteArt.Wood());
        Tex("match_head", CigaretteArt.MatchHead());
        Tex("char", CigaretteArt.Char());
        Tex("hunt_coat", CigaretteArt.HuntCoat());
        Tex("card", CigaretteArt.Card());
        Obj("zibbo_case", CigaretteArt.ZibboCase());
        Obj("zibbo_chimney", CigaretteArt.ZibboChimney());
        Obj("zibbo_lid", CigaretteArt.ZibboLid());
        Obj("zibbo_wheel", CigaretteArt.Wheel(ToolGeometry.ZibboWheelRadius, 0.0055f));
        Obj("surv_body", CigaretteArt.SurvBody());
        Obj("surv_cap", CigaretteArt.SurvCap());
        Obj("surv_wheel", CigaretteArt.Wheel(ToolGeometry.SurvWheelRadius, 0.0045f));
        Obj("box_sleeve", CigaretteArt.MatchboxSleeve());
        Obj("box_tray", CigaretteArt.MatchboxTray());
        Obj("match", CigaretteArt.Match());
        Obj("hunt_match", CigaretteArt.HuntMatch());
        Obj("hunt_card", CigaretteArt.HuntCard());
        Obj("card_striker", CigaretteArt.CardStriker());

        // the shared geometry, for tools/clips (grips, flame points, part pivots)
        var inv2 = CultureInfo.InvariantCulture;
        string F(float x) => x.ToString("R", inv2);
        string A(float[] a) => "[" + string.Join(", ", Array.ConvertAll(a, F)) + "]";
        var json = new StringBuilder("{\n");
        foreach (var f in typeof(ToolGeometry).GetFields())
        {
            var v = f.GetValue(null);
            var text = v is float[] arr ? A(arr) : v is float fl ? F(fl) : Convert.ToString(v, inv2);
            json.Append($"  \"{f.Name}\": {text},\n");
        }

        json.Append("  \"_\": 0\n}\n");
        File.WriteAllText(Path.Combine(dir, "tools.json"), json.ToString());

        // the pack faces layout (PackLayout), for tools/art/packtemplates.py: each face's UV rectangle and its frame on the
        // vanilla box (right / up on the template, normal, centre, size), so the templates and the in-game mesh agree
        var pj = new StringBuilder("{\n");
        pj.Append($"  \"textureSize\": {PackLayout.TextureSize},\n  \"faces\": {{\n");
        var faces = PackLayout.Faces;
        string P3(CigaretteArt.V3 v) => $"[{F(v.X)}, {F(v.Y)}, {F(v.Z)}]";
        for (var i = 0; i < faces.Length; i++)
        {
            var r = PackLayout.RectOf(faces[i]);
            var fr = PackLayout.Frame(faces[i]);
            pj.Append($"    \"{faces[i]}\": {{\"rect\": [{F(r.U)}, {F(r.V)}, {F(r.W)}, {F(r.H)}], \"right\": {P3(fr.Right)}, \"up\": {P3(fr.Up)}, " +
                      $"\"normal\": {P3(fr.Normal)}, \"centre\": {P3(fr.Centre)}, \"size\": [{F(fr.Width)}, {F(fr.Height)}]}}" +
                      (i + 1 < faces.Length ? ",\n" : "\n"));
        }

        pj.Append("  }\n}\n");
        File.WriteAllText(Path.Combine(dir, "pack_layout.json"), pj.ToString());
        Console.WriteLine($"wrote {dir}");
    }
}
