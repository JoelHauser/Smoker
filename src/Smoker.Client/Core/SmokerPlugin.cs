using BepInEx;
using SPTushonka.Reflection.Il2Cpp;
using BepInEx.Unity.IL2CPP;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    internal enum LightVariant { Auto, Shield, TwoStrike, Open }

    // how the cigarette comes out of the pack before the light-up (tools/clips/pack.py STARTS)
    internal enum PackStartChoice { Auto, ToTheMouth, Pull }

    // the grip a smoke is held in (ClipLibrary.SmokeClips, in this order)
    internal enum GripChoice { Auto, V, Pinch, Cupped }

    // the small draws that get a cigarette going while the flame is at the tip (Joel's brief, point 3)
    internal enum PuffChoice { Auto, TwoShort, ShortThenLonger, DrawPauseDraw, Off }

    // names match the segment names in the smoking clip (tools/clips style_classic.smoke_library)
    internal enum SmokeCycle { Auto, Classic, Long, Double, Low, Quick, Side, Deep, Across, Tap, Inspect, Adjust, Glance, Rest, Still, Out }

    internal enum DiscardVariant { Auto, Flick, Roll, Side }

    // Auto, then the Tool / Brand values in order (ToolArt.cs)
    internal enum ToolChoice { Auto, Disposable, Zibbo, GoldZibbo, SurvL }

    internal enum BrandChoice { Auto, Generic, Apollo, Malboro, Wilston, Strike }

    // the rare golden cigarette (1 in 100 per cigarette, Ignition.IsGolden): Auto rolls, the others force it for testing
    internal enum GoldenSequence { Auto, ReadAndToss, ReadAndRoll, CatchTheLight }
    internal enum CrumpleChoice { Auto, FirmSqueeze, TwoSqueezes, ShutAndCrush }
    internal enum GoldenChoice { Auto, Normal, Golden }

    // which suspect of the pack's black spots is taken away (PackModel.Test)
    internal enum PackShadingTest { Normal, PlainWalls, FlatNormals, NoProbes, WallsOnly }

    [BepInPlugin(Guid, "Smoker", Version)]
    public sealed class SmokerPlugin : BasePlugin
    {
        /// <summary>Set when the plugin could not start: its runner then does nothing.</summary>
        internal static bool Disabled;

        public const string Guid = "com.mybutthasarash.smoker";

        /// <summary>The GUID before 2026-12-07; its settings file is carried over once (OwnSettingsFrom).</summary>
        private const string OldGuid = "com.smoker.client";
        public const string Version = "2.1.0";

        /// <summary>The loaded plugin, for its runner to call into.</summary>
        internal static SmokerPlugin Instance;

        internal static ManualLogSource Logger;
        internal static ConfigEntry<bool> Notifications, SmokeThroughMasks;
        internal static ConfigEntry<bool> LookDown;
        internal static ConfigEntry<bool> DebugLog;
        internal static ConfigEntry<float> SmokeSeconds;
        internal static ConfigEntry<float> CigarMinutes;
        internal const float DefaultCigarMinutes = 10f;           // (Joel 2026-12-26: "longer smoke times on the cigars than the cigs")

        /// <summary>Seconds a smoke lasts from the light, as set in F12 (0: the pack's own use time, cigarettes only).</summary>
        internal static float SecondsFor(bool cigar) =>
            cigar ? (CigarMinutes != null ? CigarMinutes.Value : DefaultCigarMinutes) * 60f : SmokeSeconds != null ? SmokeSeconds.Value : 0f;

        internal const float DefaultSmokeSeconds = 300f;           // (Joel 2026-12-04: five minutes, counted from the light)
        internal static ConfigEntry<LightVariant> ForceLight;
        internal static ConfigEntry<PackStartChoice> ForcePackStart;
        internal static ConfigEntry<ArmedGesture> ForceArmedGesture;
        internal static ConfigEntry<bool> InspectNow;
        internal static ConfigEntry<KeyboardShortcut> InspectKey, PutOutKey;
        internal static ConfigEntry<float> SoundVolume;
        internal static ConfigEntry<CigaretteShadingTest> CigaretteShadingChoice;
        internal static ConfigEntry<int> ForceWear;
        internal static ConfigEntry<int> ForceLeft;
        internal static ConfigEntry<SmokeCycle> ForceCycle;
        internal static ConfigEntry<GripChoice> ForceGrip;
        internal static ConfigEntry<PuffChoice> ForcePuffs;
        internal static ConfigEntry<DiscardVariant> ForceDiscard;
        // the flame's light on the hands (Joel, 2026-11-24: 2, fixed; was the F12 'Lighter glow', default 1)
        internal const float LighterLight = 2f;
        internal static ConfigEntry<float> Pace;
        internal static ConfigEntry<ToolChoice> ForceTool;
        internal static ConfigEntry<SmokingMode> DefaultMode;
        internal static ConfigEntry<KeyboardShortcut> ToggleModeKey;
        internal static ConfigEntry<KeyboardShortcut> ReadyKey, LoweredKey;
        internal static ConfigEntry<string> MouthOpen, MouthCovering;
        internal static ConfigEntry<BrandChoice> ForceBrand;
        internal static ConfigEntry<GoldenChoice> ForceGolden;
        internal static ConfigEntry<GoldenSequence> ForceGoldenSequence;
        internal static ConfigEntry<CrumpleChoice> ForceCrumple;
        internal static ConfigEntry<KeyboardShortcut> SpotKey;
        internal static ConfigEntry<bool> FlameCapture;
        internal static ConfigEntry<PackShadingTest> PackShading;
        internal static ConfigEntry<float> EmberBrightness, FlameBrightness, SmokeOpacity, SmokeBrightness;
        internal static ConfigEntry<float> ArmedLooks;

        public override void Load()
        {
            Logger = Log;

            // IL2CPP: BasePlugin is not a MonoBehaviour, so Unity callbacks run on an injected component.
            Il2CppInjection.RegisterAll(typeof(SmokerPlugin).Assembly, Log);
            Instance = this;
            AddComponent<SmokerPluginRunner>();
            OwnSettingsFrom(OldGuid);
            CigarPreview.Bind(Config);      // (first, so its section heads the F12 page)
            Config.Remove(Config.Bind("General", "Smoke info", true).Definition);     // (2026-12-12: folded into Notifications)
            // ("Show notifications", not "Notifications": that name was the first version's tracker switch, still removed below)
            Notifications = Config.Bind("General", "Show notifications", true,
                "Show Smoker's messages in the game's notifications: weapon up / weapon down, why a cigarette can't be lit (no lighter, " +
                "mouth covered...) and what's left in the pack after each cigarette. Off: none of them.");
            SmokeThroughMasks = Config.Bind("General", "Smoke through masks and face shields", false,
                "On: masks, helmet mandibles and lowered face shields no longer stop you smoking or make the cigarette fall; it is drawn " +
                "through them. Off: take the mask off or raise the shield first.");
            SmokeSeconds = Config.Bind("General", "Smoke duration (seconds)", DefaultSmokeSeconds,
                Hidden("How long one cigarette burns once it is lit (taking it from the pack, a golden one's reveal and the " +
                                      "lighting come before it and don't count), armed or not; the PMC fills it with drags and pauses at their " +
                                      "own pace and the cigarette burns down over it. Takes effect on the next cigarette. 0 uses the pack's own " +
                                      "use time (server config smokeSeconds).", new AcceptableValueRange<float>(0f, 900f)));
            CigarMinutes = Config.Bind("General", "Cigar smoke time (minutes)", DefaultCigarMinutes,
                new ConfigDescription("How long a cigar burns once it's lit. A cigarette lasts about 5. Takes effect on the next cigar.",
                    new AcceptableValueRange<float>(1f, 30f)));
            // (2026-12-04, Joel: five minutes by default. A config still at the old default, 30, is moved to it once; any other value is
            // the player's and kept. "Config version" records that it was done.)
            var version = Config.Bind("Internal", "Config version", 0, new ConfigDescription("Smoker's settings migrations (don't change).", null,
                new ConfigurationManagerAttributes { Browsable = false }));
            if (version.Value < 2)
            {
                if (UMath.Abs(SmokeSeconds.Value - 30f) < 0.001f)
                {
                    SmokeSeconds.Value = DefaultSmokeSeconds;
                    Logger.LogInfo($"Smoker: smoke duration moved from the old default (30 s) to {DefaultSmokeSeconds:0} s");
                }

                version.Value = 2;
            }
            SoundVolume = Config.Bind("General", "Smoking sounds", 1f,
                new ConfigDescription("How loud the lighter, the drags and the exhales are (0 turns them off; the game's own volume applies too). Only heard " +
                                      "close by; bots never hear them.", new AcceptableValueRange<float>(0f, 2f)));
            LookDown = Config.Bind("General", "Look down while smoking", true,
                Hidden("Apply the animations' full head movement whatever your Head Bobbing setting (the game scales animation " +
                "camera moves by Head Bobbing). The light-up is framed for a level view either way."));
            DebugLog = Config.Bind("Debug", "Animation diagnostics", false,
                Hidden("Log hand, prop, IK and view-squash measurements during each smoke (for tuning the animation; off for normal play)."));
            ForceArmedGesture = Config.Bind("Debug", "Force armed gesture", ArmedGesture.Auto,
                Hidden("Testing, with armed smoking: what the left hand takes the cigarette for (Discard counts as Auto). Puffs with both hands on the weapon go on by themselves."));
            InspectNow = Config.Bind("Debug", "Inspect now", false,
                Hidden("Testing, with an armed cigarette in the lips: tick it and the left hand takes the cigarette out for a look as soon as it is " +
                "free (it waits up to 20 s; with diagnostics on, the log says what for). Unticks itself."));
            InspectNow.Value = false;
            InspectKey = Config.Bind("Debug", "Inspect now key", KeyboardShortcut.Empty, Hidden("Testing: the same on a key. Unbound by default."));
            PutOutKey = Config.Bind("General", "Throw away cigarette (weapon up)", KeyboardShortcut.Empty,
                "While smoking with your weapon up: the left hand takes the cigarette and tosses it. Using a pack again does the same. " +
                "In the ordinary smoke, left click throws it away. Unbound by default.");
            // (the 2026-11-29 test tool: it showed the body inside the camera)
            Config.Remove(Config.Bind("Debug", "Capture hand contact", false).Definition);
            PackShading = Config.Bind("Debug", "Pack shading test", PackShadingTest.Normal,
                Hidden("Testing, for black spots on the pack in the hands: each choice takes one suspect away (PlainWalls: no pack art; FlatNormals: no " +
                "bump map; NoProbes: no light or reflection probes; WallsOnly: no inside and no cigarettes). Takes effect on the next smoke."));
            CigaretteShadingChoice = Config.Bind("Debug", "Cigarette shading test", CigaretteShadingTest.Normal,
                Hidden("Testing, for black spots on the cigarette: each choice takes one suspect away, at once (NoShadowsOnIt, FlatNormals: no bump map; " +
                "NoProbes; NoShine; StandardShader; NoTint: no per-cigarette colour; OtherLayer). Keep the pose and change one at a time."));
            ForceWear = Config.Bind("Debug", "Force cigarette wear", -1,
                Hidden("Testing: every cigarette shows this wear. -1: each cigarette its own.", new AcceptableValueRange<int>(-1, CigaretteArt.WearVariants - 1)));
            ForceLeft = Config.Bind("Debug", "Force cigarettes left", -1,
                Hidden("Testing: the pack you open shows this many cigarettes, the one you take counted (1: the last one, the " +
                                      "empty pack is crumpled and thrown away). Looks only: the pack's real count is used as always. -1: the real count.",
                                      new AcceptableValueRange<int>(-1, PackShape.Capacity)));
            ForceLight = Config.Bind("Debug", "Force lighting variant", LightVariant.Auto,
                Hidden("Testing: always light up this way, any lighter (Shield: one strike, the free hand cupped round the flame; TwoStrike: a dud " +
                "spark first, shielded; Open: one strike, no shield, the free hand rests low). Auto picks one at random, not the same twice in a row. " +
                "The pack's last cigarette and a golden one always light shielded."));
            ForcePackStart = Config.Bind("Debug", "Force pack start", PackStartChoice.Auto,
                Hidden("Testing: always take the cigarette out of the pack this way (ToTheMouth: the pack brought to the lips, they take it; Pull: " +
                "the other hand draws it out and puts it in the lips). Auto picks one at random."));
            ForceGrip = Config.Bind("Debug", "Force grip", GripChoice.Auto,
                Hidden("Testing: hold every cigarette this way (V: between index and middle; Pinch: thumb and index; Cupped: the lit end " +
                "turned into the hand). Auto picks one per cigarette, not the same twice in a row. Armed smoking (weapon ready) is never in the V: " +
                "there V means the pinch, Auto picks between Pinch and Cupped."));
            ForcePuffs = Config.Bind("Debug", "Force lighting puffs", PuffChoice.Auto,
                Hidden("Testing: the draws taken while the cigarette catches (TwoShort; ShortThenLonger; DrawPauseDraw: three quick ones; " +
                "fewer where the light-up leaves less time). Auto picks one per cigarette, not the same twice in a row. Off: no lighting draws."));
            ForceCycle = Config.Bind("Debug", "Force smoking cycle", SmokeCycle.Auto,
                Hidden("Testing: always play this drag or idle (when it fits in the time left). Drags: Classic, Long (elbow propped), " +
                "Double, Low (arm hanging), Quick (short puff), Side (side-on from the right), Deep (long pull, breath held), " +
                "Across (forearm across the body). Idles: Tap, Inspect, Adjust, Glance, Rest, Still, Out (hand held out). " +
                "Auto mixes drags with idles between them, mostly quiet ones."));
            // (Joel 2026-12-07: the lighter is a player's choice in F12 General; until then it was the hidden Debug "Force ignition
            // tool", whose value carries over once)
            var oldTool = Config.Bind("Debug", "Force ignition tool", ToolChoice.Auto);
            ForceTool = Config.Bind("General", "Lighter", ToolChoice.Auto,
                "Which lighter you light up with. Auto: the first one you carry, in the order disposable, Zibbo, SurvL, Golden Zibbo. " +
                "Any other choice is always that one, whatever you carry. Your own player only: other players see what they carry.");
            if (oldTool.Value != ToolChoice.Auto && ForceTool.Value == ToolChoice.Auto)
            {
                ForceTool.Value = oldTool.Value;
            }

            Config.Remove(oldTool.Definition);
            ForceGolden = Config.Bind("Debug", "Force golden cigarette", GoldenChoice.Auto,
                Hidden("Testing: Golden makes every cigarette you light the rare golden one, Normal never (your own player only). " +
                "Auto: each cigarette has its own independent 1 in 100 (1%) chance, fixed for that cigarette of that pack: " +
                "re-lighting an interrupted one, reloading or another player looking can't reroll it. Not one in every " +
                "100: a pack of 20 holds at least one about 18% of the time."));
            ForceGoldenSequence = Config.Bind("Debug", "Force golden sequence", GoldenSequence.Auto,
                Hidden("Testing: the golden cigarette's animation (with \"Force golden cigarette\"). The two new ones play only when the pack goes to " +
                "the mouth (\"Force pack start\") and it isn't the pack's last cigarette."));
            ForceCrumple = Config.Bind("Debug", "Force pack crumple", CrumpleChoice.Auto,
                Hidden("Testing: how the empty pack is crushed (with \"Force cigarettes left\" at 1). A golden last cigarette always plays the first."));
            FlameCapture = Config.Bind("Debug", "Flame capture at the tip", false,
                Hidden("Temporary (2026-12-05, the flame that vanishes at the cigarette): the first time each light-up's flame meets the tip during a puff, " +
                "the game pauses a moment and takes a series of screenshots (cigarette hidden, lighter hidden, hands hidden, shadows / lights / " +
                "camera effects off one at a time) into BepInEx/SmokerFlameCapture. Light each lighter once, shielded and unshielded. Off by default."));
            SpotKey = Config.Bind("Debug", "Black spot capture", KeyboardShortcut.Empty,
                Hidden("Temporary: press while black spots show and hold still for a few seconds. Takes one screenshot per suspect (shadows, lights, " +
                "materials, camera effects, hands), each put back, into BepInEx/SmokerBlackSpots. The screen flickers meanwhile. Unbound by default."));
            ForceBrand = Config.Bind("Debug", "Force cigarette brand", BrandChoice.Auto,
                Hidden("Testing: always smoke this brand's cigarette (your own player only). Auto follows the pack."));
            Pace = Config.Bind("General", "Animation pace", 0.9f,
                Hidden("How fast the smoking animations play (1 = as made; lower is slower and more relaxed). " +
                                      "Replaces the game's skill speed-up while you smoke.", new AcceptableValueRange<float>(0.6f, 1.5f)));
            ForceDiscard = Config.Bind("Debug", "Force discard variant", DiscardVariant.Auto,
                Hidden("Testing: always get rid of the cigarette this way. Auto picks one at random, not the same twice in a row."));

            DefaultMode = Config.Bind("General", "Default smoking mode", SmokingMode.WeaponReady,
                "What using a pack does. WeaponReady: light up, then the cigarette stays in your lips and the weapon comes back; your left " +
                "hand takes it when it's free, and tosses the butt. WeaponLowered: the whole smoke with the weapon away. Changed here, a " +
                "cigarette already lit keeps its mode (the toggle key changes it over too). Without a gun in your hands, or left-shouldered or mounted, it is always WeaponLowered. " +
                "Other players in Fika don't see the cigarette while your weapon is up.");
            ReadyKey = Config.Bind("General", "Smoke with weapon ready", KeyboardShortcut.Empty,
                "Light a cigarette from your pockets, rig or backpack, then smoke it with the weapon up. Takes the pack you used last; otherwise " +
                "pockets, then rig, then backpack, the fullest pack last. Does nothing to a cigarette already lit. Unbound by default.");
            LoweredKey = Config.Bind("General", "Smoke with weapon lowered", KeyboardShortcut.Empty,
                "The same, smoking with the weapon away for the whole cigarette. Unbound by default.");
            ToggleModeKey = Config.Bind("General", "Toggle smoking mode", KeyboardShortcut.Empty,
                "Switches \"Default smoking mode\" between weapon up (WeaponReady) and weapon down (WeaponLowered), once per press, and says which " +
                "in the game's notifications. It doesn't start a smoke. Pressed with a cigarette lit, that one changes over too: weapon up, it stays " +
                "in your lips at the next drag and the weapon comes back; weapon down, your hands come up and take it from your lips (a pack " +
                "on you is needed for that, but no cigarette is taken from it). Unbound by default.");
            DefaultMode.SettingChanged += (_, __) => SmokeStart.ModeChanged();
            ArmedLooks = Config.Bind("General", "Weapon-up inspections (per 5 minutes)", 2f,
                Hidden("Smoking with the weapon up: about how often the left hand takes the cigarette out for a look, on average over " +
                                      "five minutes. 2: usually one to three in a five-minute cigarette, never within 70 s of each other or in the first " +
                                      "35 s. A look that can't be taken (patrol or short brace, the hand busy) is skipped, never made up for later. Drags " +
                                      "and puffs aren't affected. 0: no looks. Takes effect on the next cigarette.", new AcceptableValueRange<float>(0f, 6f)));
            MouthOpen = Config.Bind("Compatibility", "Gear that leaves the mouth free", "",
                Hidden("Item ids (template ids), separated by commas: worn items you can smoke in although the mod thinks they cover the mouth. " +
                "For modded masks and helmets. See docs/mouth-gear.md."));
            MouthCovering = Config.Bind("Compatibility", "Gear that covers the mouth", "",
                Hidden("Item ids, separated by commas: worn items you can't smoke in although the mod thinks they leave the mouth free. One with a " +
                "hinge still opens when it's raised."));
            Config.Remove(Config.Bind("Experimental", "Smoke with your weapon up", false).Definition);
            EmberBrightness = Config.Bind("Visuals", "Ember brightness", 1f,
                Hidden("How brightly the coal glows, at rest and on a drag (1 = as made).", new AcceptableValueRange<float>(0.25f, 2f)));
            FlameBrightness = Config.Bind("Visuals", "Flame brightness", 1f,
                Hidden("How bright lighter flames are drawn (1 = as made; lower it if bloom washes them out).",
                    new AcceptableValueRange<float>(0.25f, 1.5f)));
            SmokeOpacity = Config.Bind("Visuals", "Smoke opacity", 1f,
                Hidden("How thick the cigarette's smoke and your exhale look (1 = as made).", new AcceptableValueRange<float>(0.25f, 2f)));
            SmokeBrightness = Config.Bind("Visuals", "Smoke brightness", 1f,
                Hidden("How light the smoke is drawn, on top of what the scene's light gives it (1 = as made).",
                    new AcceptableValueRange<float>(0.5f, 1.5f)));

            // settings that no longer exist, taken out of the file: the cigarette's shader is automatic (GameFinish); the
            // tracker switch and its messages went with the systems they controlled
            Config.Remove(Config.Bind("Visuals", "Game shader on cigarettes", true).Definition);
            Config.Remove(Config.Bind("General", "Weapon-up cigarette angle", 12f).Definition);       // (fixed at 25: ArmedSmoke.ExtraAngle)
            Config.Remove(Config.Bind("Debug", "Experimental: matches", false).Definition);           // (matches removed, 2026-12-07)
            Config.Remove(Config.Bind("General", "Enabled", true).Definition);
            Config.Remove(Config.Bind("General", "Notifications", true).Definition);
            Config.Save();

            Backend.LoadConfig();

            EngineCheck.Run();
            EnergyDrainIcon.Register();
            SmokerPatch.EnableAll();
            SmokingApplyItemPatch.Patch();
            HandsSetup.Patch();
            LighterRule.Patch();
            PackArt.Patch();

            AddComponent<RaidTracker>();
            AddComponent<CigarPreview>();
            Logger.LogInfo($"Smoker {Version} loaded");
        }

        /// <summary>A setting kept out of the F12 menu (Joel 2026-12-07: most settings hidden). It is still in the .cfg file and works
        /// as before; BetterBepInEx lists it with "Show hidden".</summary>
        internal static ConfigDescription Hidden(string text, AcceptableValueBase range = null) =>
            new ConfigDescription(text, range, new ConfigurationManagerAttributes { Browsable = false });

        /// <summary>The settings saved under an older GUID's file, taken over the first time this GUID has none of its own (Joel
        /// 2026-12-07: the GUID became com.mybutthasarash.smoker). The old file is left where it is.</summary>
        private void OwnSettingsFrom(string oldGuid)
        {
            try
            {
                var old = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, oldGuid + ".cfg");
                if (System.IO.File.Exists(Config.ConfigFilePath) || !System.IO.File.Exists(old))
                {
                    return;
                }

                System.IO.File.Copy(old, Config.ConfigFilePath);
                Config.Reload();
                Logger.LogInfo($"Smoker: settings carried over from {oldGuid}.cfg (that file is left as it was)");
            }
            catch (System.Exception ex)
            {
                Logger.LogWarning($"Smoker: the settings in {oldGuid}.cfg couldn't be carried over, starting from the defaults: {ex.Message}");
            }
        }

        internal void PluginOnDestroy()
        {
            ArmedSmoke.EndAll();
            SmokeAudio.Silence();
            SmokeAudio.Unhook();
            EnergyDrainIcon.Unload();
            KeepHidden.Unhook();
            TipGlow.Unhook();
            BodyStage.Unload();
        }
    }

    /// <summary>Runs the plugin's Unity callbacks (BasePlugin itself is not a MonoBehaviour on IL2CPP).</summary>
    public class SmokerPluginRunner : UnityEngine.MonoBehaviour
    {
        public SmokerPluginRunner(System.IntPtr pointer) : base(pointer) { }

        private void OnDestroy()
        {
            if (SmokerPlugin.Disabled || SmokerPlugin.Instance == null) return;
            SmokerPlugin.Instance.PluginOnDestroy();
        }
    }
}
