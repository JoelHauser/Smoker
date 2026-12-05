using System.Collections.Generic;
using System.Linq;
using Smoker.Client;
using Smoker.Server;
using SPTarkov.Server.Core.Models.Enums;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>A cigarette's extra effects: what the server accepts, what it writes for the game, and the client's dose rules for the
    /// slower energy drain.</summary>
    public class SmokeEffectsTests
    {
        private static List<string> Errors(params VariantEffect[] effects)
        {
            var errors = new List<string>();
            SmokeEffects.Validate(effects.ToList(), errors);
            return errors;
        }

        [Fact]
        public void SuperwaterLikeSetIsValidAndBecomesGameBuffs()
        {
            var effects = new[]
            {
                new VariantEffect { Type = "healthRate", Value = 1, Delay = 3, Duration = 60 },
                new VariantEffect { Type = "skill", Skill = "Endurance", Value = 1, Delay = 1, Duration = 600 },
                new VariantEffect { Type = "skill", Skill = "Strength", Value = 1, Delay = 1, Duration = 600 },
                new VariantEffect { Type = "cureRadiation" },
                new VariantEffect { Type = "energyDrain", Value = 25, Duration = 300 },
            };
            Assert.Empty(Errors(effects));

            var buffs = SmokeEffects.Buffs(effects);
            Assert.Equal(3, buffs.Count);   // the cure and the drain are not buffs
            Assert.Equal(("HealthRate", 1.0, 60.0, 3.0, true), (buffs[0].BuffType, buffs[0].Value, buffs[0].Duration, buffs[0].Delay, buffs[0].AbsoluteValue));
            Assert.Equal(("SkillRate", "Endurance", 600.0), (buffs[1].BuffType, buffs[1].SkillName, buffs[1].Duration));
            Assert.All(buffs, b => Assert.Equal(1, b.Chance));
            Assert.Equal(new[] { DamageEffectType.RadExposure }, SmokeEffects.Cures(effects));
            Assert.Equal(25, SmokeEffects.EnergyDrain(effects)!.Value);
        }

        [Fact]
        public void WeightLimitIsAFractionLikeTheGames()
        {
            var b = SmokeEffects.Buffs(new[] { new VariantEffect { Type = "weightLimit", Value = 0.15, Duration = 120 } }).Single();
            Assert.Equal("WeightLimit", b.BuffType);
            Assert.False(b.AbsoluteValue);
        }

        [Theory]
        [InlineData("energyDrain", 0, 300)]      // nothing
        [InlineData("energyDrain", 95, 300)]     // would nearly stop the drain
        [InlineData("energyDrain", -10, 300)]    // would speed it up
        [InlineData("energyDrain", 25, 30)]      // shorter than the game's one-minute drain tick
        [InlineData("energyDrain", 25, 7200)]
        [InlineData("healthRate", 50, 60)]
        [InlineData("skill", 1.5, 60)]           // skills are whole levels
        [InlineData("tremor", 0, 0)]             // timed: needs a duration
        public void OutOfRangeIsRefused(string type, double value, double duration) =>
            Assert.NotEmpty(Errors(new VariantEffect { Type = type, Skill = "Strength", Value = value, Duration = duration }));

        [Fact]
        public void UnknownTypeSkillAndDuplicatesAreRefused()
        {
            Assert.NotEmpty(Errors(new VariantEffect { Type = "nicotine", Value = 1, Duration = 60 }));
            Assert.NotEmpty(Errors(new VariantEffect { Type = "skill", Skill = "Sniping", Value = 1, Duration = 60 }));
            Assert.NotEmpty(Errors(new VariantEffect { Type = "energyRate", Value = 0.1, Duration = 60 }, new VariantEffect { Type = "energyRate", Value = 0.2, Duration = 60 }));
            Assert.Empty(Errors(new VariantEffect { Type = "skill", Skill = "Strength", Value = 1, Duration = 60 }, new VariantEffect { Type = "skill", Skill = "Memory", Value = -1, Duration = 60 }));
            Assert.NotEmpty(Errors(Enumerable.Range(0, 17).Select(i => new VariantEffect { Type = "skill", Skill = SmokeEffects.Skills[i % 13], Value = 1, Duration = 60 }).ToArray()));
        }

        [Fact]
        public void VariantWithBadEffectIsSkippedWithAMessage()
        {
            var v = new VariantConfig { Id = "x", ItemId = "573476f124597737e04bf328" };
            v.Gameplay.Effects = new List<VariantEffect> { new() { Type = "energyDrain", Value = 200, Duration = 60 } };
            var errors = Variants.Validate(v, new Smoker.Server.SmokerConfig(), _ => true, new HashSet<string>(), new HashSet<string>());
            Assert.Contains(errors, e => e.Contains("gameplay.effects[0].value"));
        }

        // ---- the client's slower energy drain: doses

        [Fact]
        public void DrainIsScaledOnlyWhileTheDoseLasts()
        {
            var doses = new List<EnergyDrain.Dose>();
            EnergyDrain.Add(doses, "northline", 25, 10, 300, 100);
            Assert.Equal(1f, EnergyDrain.Factor(doses, 105));       // the delay
            Assert.Equal(0.75f, EnergyDrain.Factor(doses, 110), 5);
            Assert.Equal(0.75f, EnergyDrain.Factor(doses, 409), 5);
            Assert.Equal(1f, EnergyDrain.Factor(doses, 410));       // over
        }

        [Fact]
        public void SameKindRestartsNeverAddsUp()
        {
            var doses = new List<EnergyDrain.Dose>();
            EnergyDrain.Add(doses, "northline", 25, 0, 300, 0);
            EnergyDrain.Add(doses, "northline", 25, 0, 300, 200);    // a second one 200 s in
            Assert.Single(doses);
            Assert.Equal(0.75f, EnergyDrain.Factor(doses, 250), 5); // not 50%
            Assert.Equal(0.75f, EnergyDrain.Factor(doses, 499), 5); // the time started again
            Assert.Equal(1f, EnergyDrain.Factor(doses, 500));       // not 600: no stacked time
        }

        [Fact]
        public void DifferentKindsTakeTheStrongest()
        {
            var doses = new List<EnergyDrain.Dose>();
            EnergyDrain.Add(doses, "a", 25, 0, 600, 0);
            EnergyDrain.Add(doses, "b", 60, 0, 100, 0);
            Assert.Equal(0.4f, EnergyDrain.Factor(doses, 50), 5);   // 60%, not 85%
            Assert.Equal(0.75f, EnergyDrain.Factor(doses, 150), 5); // b over, a still on
        }

        [Fact]
        public void IconShowsTheDoseInEffect()
        {
            var doses = new List<EnergyDrain.Dose>();
            EnergyDrain.Add(doses, "a", 25, 0, 600, 0);
            EnergyDrain.Add(doses, "b", 60, 30, 100, 0);
            Assert.Equal("a", EnergyDrain.Current(doses, 10)!.Kind);   // b not started yet
            Assert.Equal("b", EnergyDrain.Current(doses, 50)!.Kind);   // the strongest
            Assert.Equal("a", EnergyDrain.Current(doses, 200)!.Kind);  // b over
            Assert.Null(EnergyDrain.Current(doses, 600));               // all over: no icon
        }

        [Theory]
        [InlineData(25f, 252, "Energy drains 25% slower (252)")]
        [InlineData(12.5f, 0, "Energy drains 12.5% slower")]
        [InlineData(25f, 9000, "Energy drains 25% slower")]           // the game's own rule: no seconds past two hours
        public void IconTextIsTheGamesWording(float percent, int left, string text) =>
            Assert.Equal(text, EnergyDrainIcon.Text(percent, left));

        [Fact]
        public void NeverStopsOrReversesTheDrain()
        {
            var doses = new List<EnergyDrain.Dose>();
            EnergyDrain.Add(doses, "x", 500, 0, 60, 0);
            Assert.Equal(0.1f, EnergyDrain.Factor(doses, 1), 5);
            EnergyDrain.Add(doses, "y", -50, 0, 60, 0);
            Assert.Equal(0.1f, EnergyDrain.Factor(doses, 1), 5);
            Assert.True(EnergyDrain.Factor(doses, 1) > 0);
        }

        [Fact]
        public void TheBuffPrefixMatchesTheServers() =>
            Assert.Equal(SmokeEffects.BuffsPrefix, StimStrength.BuffsPrefix);
    }
}
