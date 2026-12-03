using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>Not a check: with SMOKER_PACK_DUMP=folder set, writes the pack's arrangement per count and its crumple as OBJs for
    /// tools/clips previews (.work/lastpack/look.py). Does nothing otherwise.</summary>
    public class PackDump
    {
        [Fact]
        public void Dump()
        {
            var dir = Environment.GetEnvironmentVariable("SMOKER_PACK_DUMP");
            if (string.IsNullOrEmpty(dir))
            {
                return;
            }

            Directory.CreateDirectory(dir);
            var b = new PackShape.Box { X0 = -PackLayout.HalfWidth, X1 = PackLayout.HalfWidth, Y0 = 0f, Y1 = PackLayout.Thickness, Z0 = -PackLayout.HalfHeight, Z1 = PackLayout.HalfHeight };
            var m = PackLayout.Box(b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1);
            var (box, faces) = PackShape.FromVertices(m.Vertices, m.Normals, m.Uvs).Value;
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            for (var left = 1; left <= 20; left++)
            {
                sb.Append("count ").Append(left);
                var t = PackFill.Taken(box, left, 0);
                sb.Append(string.Format(inv, " {0} {1} {2} {3} {4} {5}", t.Filter.X, t.Filter.Y, t.Filter.Z, t.Axis.X, t.Axis.Y, t.Axis.Z));
                foreach (var c in PackFill.Arrange(box, left))
                {
                    sb.Append(string.Format(inv, " {0} {1} {2} {3} {4} {5}", c.Filter.X, c.Filter.Y, c.Filter.Z, c.Axis.X, c.Axis.Y, c.Axis.Z));
                }

                sb.AppendLine();
            }

            File.WriteAllText(Path.Combine(dir, "fill.txt"), sb.ToString());
            var body = PackCrush.Fine(PackShape.Body(box, faces), PackCrush.OuterLevels, PackCrush.CardLevels);
            var lid = PackCrush.Fine(PackShape.Lid(box, faces), PackCrush.OuterLevels, PackCrush.CardLevels);
            foreach (var c in new[] { 0f, 0.35f, 0.7f, 1f })
            {
                var o = new StringBuilder();
                var at = 1;
                foreach (var (part, shift) in new[] { (body, default(CigaretteArt.V3)), (lid, box.Hinge) })
                {
                    for (var i = 0; i < part.Count; i++)
                    {
                        var p = PackCrush.Crushed(part.At(i) + shift, c, box, 7);
                        o.AppendLine(string.Format(inv, "v {0} {1} {2}", p.X, p.Y, p.Z));
                        o.AppendLine(string.Format(inv, "vt {0} {1}", part.Uvs[i * 2], part.Uvs[i * 2 + 1]));
                    }

                    var t = part.Submeshes[0];
                    for (var i = 0; i < t.Count; i += 3)
                    {
                        o.AppendLine($"f {t[i] + at}/{t[i] + at} {t[i + 1] + at}/{t[i + 1] + at} {t[i + 2] + at}/{t[i + 2] + at}");
                    }

                    at += part.Count;
                }

                File.WriteAllText(Path.Combine(dir, $"crush_{(int)(c * 100):000}.obj"), o.ToString());
            }
        }
    }
}
