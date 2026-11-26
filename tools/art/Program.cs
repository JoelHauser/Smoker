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
        Tex("paper_gold", CigaretteArt.GoldPaper());
        Tex("filter_gold", CigaretteArt.GoldFilter());
        Tex("stamp_gold", CigaretteArt.GoldStamp());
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
        Obj("tobacco", CigaretteArt.Disc(0.00385f));
        Obj("filter_end", CigaretteArt.Cylinder(0.0039f, 0.004f, cap0: true, capUv: new[] { 0.75f, 0f, 0.25f, 1f }, u1: 0.75f));
        Obj("lighter", CigaretteArt.LighterBody());
        Obj("wheel", CigaretteArt.LighterWheel());
        Obj("flame", CigaretteArt.FlameCard(0.012f, 0.03f));

        // brands (tipping, filter end) and the ignition tools' textures and parts
        foreach (Brand b in Enum.GetValues(typeof(Brand)))
        {
            Tex("filter_" + b.ToString().ToLowerInvariant(), CigaretteArt.FilterFor(b));
            Tex("filter_end_" + b.ToString().ToLowerInvariant(), CigaretteArt.FilterEndFor(b));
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
        Console.WriteLine($"wrote {dir}");
    }
}
