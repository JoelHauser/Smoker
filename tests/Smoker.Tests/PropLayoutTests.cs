using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The props' layout (PropLayout.cs) is built in game and mirrored for the clip pipeline (tools/clips/proplayout.py):
    /// the two must agree, and the cigarette's parts must run end to end with the tip where TrueLength expects it.</summary>
    public class PropLayoutTests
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

        private static readonly string Python = File.ReadAllText(Path.Combine(Repo(), "tools", "clips", "proplayout.py"));

        private static double Number(string name)
        {
            var m = Regex.Match(Python, $@"^{name} = ([0-9.]+)\s*$", RegexOptions.Multiline);
            Assert.True(m.Success, $"{name} not found in proplayout.py");
            return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        [Fact]
        public void PythonMirrorsTheLayout()
        {
            Assert.Equal(PropLayout.Radius, Number("RADIUS"), 6);
            Assert.Equal(PropLayout.PaperStart, Number("PAPER_START"), 6);
            Assert.Equal(PropLayout.PaperLength, Number("PAPER_LENGTH"), 6);
            Assert.Equal(PropLayout.AshLength, Number("ASH_LENGTH"), 6);
            Assert.Equal(PropLayout.LighterScale, Number("LIGHTER_SCALE"), 6);
            Assert.Equal(PropLayout.FlameScale.x, Number("FLAME_SCALE"), 6);

            var flame = Regex.Match(Python, @"FLAME_POSITION = np\.array\(\[([^\]]+)\]\) \* LIGHTER_SCALE");
            Assert.True(flame.Success, "FLAME_POSITION not found in proplayout.py");
            var xyz = flame.Groups[1].Value.Split(',').Select(s => double.Parse(s.Trim(), CultureInfo.InvariantCulture) * PropLayout.LighterScale).ToArray();
            Assert.Equal(PropLayout.FlamePosition.x, xyz[0], 6);
            Assert.Equal(PropLayout.FlamePosition.y, xyz[1], 6);
            Assert.Equal(PropLayout.FlamePosition.z, xyz[2], 6);

            var names = Regex.Matches(Python, @"\(""(\w+)"", [^,]+, [^)]+\),").Select(m => m.Groups[1].Value).ToArray();
            Assert.Equal(PropLayout.CigaretteParts.Select(p => p.Name).ToArray(), names);
        }

        [Fact]
        public void PartsRunEndToEnd()
        {
            var parts = PropLayout.CigaretteParts;
            Assert.Equal(0f, parts[0].Start);
            for (var i = 1; i < parts.Length; i++)
            {
                Assert.Equal(parts[i - 1].Start + parts[i - 1].Length, parts[i].Start, 5);
            }

            Assert.Equal(PropLayout.TipZ, parts.First(p => p.Name == "Ember").Start, 6);
            Assert.Equal(0.0825f, PropLayout.TipZ, 6);           // the clips are authored for this length (TrueLength)
            Assert.True(PropLayout.SmokeZ > PropLayout.TipZ);
        }
    }
}
