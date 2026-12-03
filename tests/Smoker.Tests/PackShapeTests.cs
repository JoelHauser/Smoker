using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The opening pack (PackShape.cs) and the clip pipeline's mirror of it (tools/clips/pack.py): the numbers agree, the
    /// cigarettes fit inside, the count left in the pack follows the pack's resource, and the body and lid cut from a box
    /// cover exactly that box with its own UVs.</summary>
    public class PackShapeTests
    {
        private static string Repo()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Smoker.sln")))
                {
                    return dir.FullName;
                }
            }

            throw new InvalidOperationException("repo root (Smoker.sln) not found above " + AppContext.BaseDirectory);
        }

        private static readonly string Python = File.ReadAllText(Path.Combine(Repo(), "tools", "clips", "pack.py"));

        private static double Number(string name)
        {
            var m = Regex.Match(Python, $@"^{name} = ([0-9.]+)", RegexOptions.Multiline);
            Assert.True(m.Success, $"{name} not found in pack.py");
            return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        [Fact]
        public void PythonMirrorsTheShape()
        {
            Assert.Equal(PackShape.FrontCut, Number("FRONT_CUT"), 6);
            Assert.Equal(PackShape.HingeDrop, Number("HINGE_DROP"), 6);
            Assert.Equal(PackShape.Wall, Number("WALL"), 6);
            Assert.Equal(PackShape.LidOpen, Number("LID_OPEN"), 6);
            Assert.Equal(PackShape.Pitch, Number("PITCH"), 6);
            Assert.Equal(PackShape.RowPitch, Number("ROW_PITCH"), 6);
            Assert.Equal(PackShape.Raise, Number("RAISE"), 6);
            Assert.Equal(PackLayout.HalfWidth, Number("HALF_WIDTH"), 6);
            Assert.Equal(PackLayout.Thickness, Number("THICKNESS"), 6);
            Assert.Equal(PackLayout.HalfHeight, Number("HALF_HEIGHT"), 6);
        }

        [Fact]
        public void UseTimeCoversTheStartup()
        {
            // the use is lengthened by exactly the clip seconds the pack startup adds in front of every light-up
            Assert.Equal(Ignition.PackSeconds, Number("STOWED"), 3);
            Assert.Equal(Ignition.PullSeconds, Number("PULL_STOWED"), 3);
            Assert.Equal(Ignition.GoldenCut, Number("GOLD_CUT"), 3);
            Assert.Equal(Ignition.LastSeconds, Number("LAST_STOWED"), 3);
            Assert.Contains($"LAST_SUFFIX = \"{ClipLibrary.LastSuffix}\"", Python);
            Assert.True(Ignition.PackExtraSeconds(0.9f) > Ignition.PackSeconds);
        }

        private static PackShape.Box VanillaBox() =>
            new PackShape.Box { X0 = -PackLayout.HalfWidth, X1 = PackLayout.HalfWidth, Y0 = 0f, Y1 = PackLayout.Thickness, Z0 = -PackLayout.HalfHeight, Z1 = PackLayout.HalfHeight };

        [Fact]
        public void CigarettesFitInsideAndApart()
        {
            var b = VanillaBox();
            var r = PropLayout.Radius;
            var inner = PackShape.Wall + PackShape.CollarInset + PackShape.CollarThick;
            var slots = Enumerable.Range(0, PackShape.Capacity).Select(i => PackShape.Slot(b, i)).ToArray();
            Assert.Equal(20, slots.Length);
            foreach (var (x, y) in slots)
            {
                Assert.InRange(x - r, b.X0 + inner, b.X1 - inner);
                Assert.InRange(x + r, b.X0 + inner, b.X1 - inner);
                Assert.InRange(y - r, b.Y0 + inner, b.Y1 - PackShape.Wall);
                Assert.InRange(y + r, b.Y0 + inner, b.Y1 - PackShape.Wall);
            }

            for (var i = 0; i < slots.Length; i++)
            {
                for (var j = i + 1; j < slots.Length; j++)
                {
                    var d = Math.Sqrt(Math.Pow(slots[i].X - slots[j].X, 2) + Math.Pow(slots[i].Y - slots[j].Y, 2));
                    Assert.True(d >= 2 * r, $"slots {i} and {j} overlap ({d * 1000:0.0} mm apart)");
                }
            }

            // the one taken is in the front row, and stands proud of the rest but under the closed lid
            Assert.True(slots[PackShape.DrawSlot].Y < slots.Max(s => s.Y));
            Assert.True(PackShape.DrawTopZ(b) > b.Z0 + PackShape.Wall);
            Assert.True(PackShape.DrawTopZ(b) < PackShape.TopZ(b));
            Assert.True(PackShape.TopZ(b) < b.FrontZ, "the other filters show above the front cut");
        }

        [Fact]
        public void TwentyFitAndTheyAreCigarettesLong()
        {
            Assert.Equal(20, PackShape.Capacity);
            Assert.Equal(PropLayout.TipZ, PackShape.CigaretteLength, 6);
            Assert.Equal(Enumerable.Range(0, 20), PackFill.KeepOrder(VanillaBox()).Append(PackShape.DrawSlot).OrderBy(s => s));
        }

        private static (PackShape.Box, PackShape.Face[]) FacesBox()
        {
            var b = VanillaBox();
            var m = PackLayout.Box(b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1);
            var parsed = PackShape.FromVertices(m.Vertices, m.Normals, m.Uvs);
            Assert.NotNull(parsed);
            return parsed.Value;
        }

        [Fact]
        public void BodyAndLidCoverTheBoxWithItsUvs()
        {
            var (b, faces) = FacesBox();
            var body = PackShape.Body(b, faces);
            var lid = PackShape.Lid(b, faces);
            Assert.Equal(2, body.Submeshes.Count);
            Assert.Equal(2, lid.Submeshes.Count);
            Assert.All(body.Vertices.Concat(lid.Vertices).Concat(body.Uvs).Concat(lid.Uvs), v => Assert.True(float.IsFinite(v)));

            double Area(CigaretteArt.Mesh m, CigaretteArt.V3 shift)
            {
                var a = 0.0;
                var t = m.Submeshes[0];
                for (var i = 0; i < t.Count; i += 3)
                {
                    var p0 = m.At(t[i]) + shift;
                    var e1 = m.At(t[i + 1]) + shift - p0;
                    var e2 = m.At(t[i + 2]) + shift - p0;
                    a += CigaretteArt.V3.Cross(e1, e2).Length / 2.0;
                }

                return a;
            }

            var box = 2.0 * (b.Width * b.Depth + b.Width * b.Height + b.Depth * b.Height);
            Assert.Equal(box, Area(body, default) + Area(lid, b.Hinge), 6);

            // every outer vertex keeps a UV inside its own face's rectangle on the template
            foreach (var (m, shift) in new[] { (body, default(CigaretteArt.V3)), (lid, b.Hinge) })
            {
                foreach (var i in m.Submeshes[0].Distinct())
                {
                    var n = m.NormalAt(i);
                    var axis = Math.Abs(n.X) > 0.5f ? 0 : Math.Abs(n.Y) > 0.5f ? 1 : 2;
                    var sign = (axis == 0 ? n.X : axis == 1 ? n.Y : n.Z) > 0 ? 1 : -1;
                    var f = faces.First(x => x.Axis == axis && x.Sign == sign);
                    float u = m.Uvs[i * 2], v = m.Uvs[i * 2 + 1];
                    Assert.InRange(u, f.Uvs.Where((_, k) => k % 2 == 0).Min() - 1e-5f, f.Uvs.Where((_, k) => k % 2 == 0).Max() + 1e-5f);
                    Assert.InRange(v, f.Uvs.Where((_, k) => k % 2 == 1).Min() - 1e-5f, f.Uvs.Where((_, k) => k % 2 == 1).Max() + 1e-5f);
                }
            }
        }

        [Fact]
        public void TheCollarLeavesTheThumbItsCutOut()
        {
            var (b, faces) = FacesBox();
            var body = PackShape.Body(b, faces);
            var y = b.Y0 + PackShape.CollarInset;
            var t = body.Submeshes[1];
            for (var i = 0; i < t.Count; i += 3)
            {
                var c = (body.At(t[i]) + body.At(t[i + 1]) + body.At(t[i + 2])) * (1f / 3f);
                var cutOut = Math.Abs(c.X) < PackShape.NotchWidth * 0.5f - PackShape.NotchSlope && c.Z < b.FrontZ - 0.0005f
                             && Math.Abs(c.Y - y) < PackShape.CollarThick * 1.5f;
                Assert.False(cutOut, $"card in the cut-out at {c.X:0.0000}, {c.Z:0.0000}");
            }
        }

        [Fact]
        public void TheCutRunsFromTheFrontToTheHinge()
        {
            var b = VanillaBox();
            Assert.Equal(b.FrontZ, b.CutZ(b.Y0), 6);
            Assert.Equal(b.HingeZ, b.CutZ(b.Y1), 6);
            Assert.True(b.HingeZ < b.FrontZ, "the hinge is higher than the front cut (the lid's front reaches lower)");
        }
    }
}
