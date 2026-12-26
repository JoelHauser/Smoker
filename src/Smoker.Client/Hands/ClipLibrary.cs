using System.Collections.Generic;
using System.IO;
using System.Linq;
using EFT.InventoryLogic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>smoker.bundle beside the DLL: the authored clips (tools/clips/author.py) and the shader carriers PropKit
    /// builds the props on. Which clip plays where: the snack's controller is copied once per (controller, light-up,
    /// discard, smoking library) into an override controller that plays ours in its states.</summary>
    internal static class ClipLibrary
    {
        private static AssetBundle _bundle;
        private static bool _failed;
        private static readonly Dictionary<string, AnimationClip> Clips = new Dictionary<string, AnimationClip>();
        private static readonly Dictionary<(RuntimeAnimatorController, string, string, string, string), AnimatorOverrideController> Overrides =
            new Dictionary<(RuntimeAnimatorController, string, string, string, string), AnimatorOverrideController>();

        // one smoking library per grip (GripChoice V, Pinch, Cupped); three light-ups for the disposable (LightVariant
        // Shield, TwoStrike, Open); three discards (DiscardVariant Flick, Roll, Side). The first of each set is always built.
        public static readonly string[] SmokeClips = { "smoker_smoke_1", "smoker_smoke_pinch", "smoker_smoke_cupped" };
        public static readonly string[] LightClips = { "smoker_start", "smoker_start_b", "smoker_start_c" };
        public static readonly string[] DiscardClips = { "smoker_flick", "smoker_flick_b", "smoker_flick_c" };
        public const string Lower = "smoker_lower";
        public const string Abort = "smoker_abort";
        public const string GoldenSuffix = "_goldencig";
        public const string PullSuffix = "_pull";             // the same light-up after the other pack start (pack.py PULL_SUFFIX)
        public const string LastSuffix = "_last";             // the same light-up after the last cigarette's start: crumple and throw (pack.py LAST_SUFFIX)

        private static readonly System.Random Random = new System.Random();
        private static int _lastLight = -1, _lastDiscard = -1;

        public static bool Has(string clip) => clip != null && Clips.ContainsKey(clip);

        /// <summary>A loaded clip by name, or null.</summary>
        public static AnimationClip Get(string clip) => clip != null && Clips.TryGetValue(clip, out var c) ? c : null;

        /// <summary>Whether the loaded bundle's light-ups start with the pack (pack.py: their timeline places it). An older bundle's
        /// don't, and a smoke then keeps its length (SmokeDurationPatch).</summary>
        public static bool HasPack => Load() && Clips.TryGetValue(LightClips[0], out var clip) && ToolTimeline.For(clip)?.HasPackGrip == true;

        private static AssetBundleCreateRequest _loading;

        private static string BundlePath => Path.Combine(Path.GetDirectoryName(typeof(SmokerPlugin).Assembly.Location) ?? ".", "smoker.bundle");

        /// <summary>Loads the bundle and builds the props, once. False if either failed (logged once): smoking then keeps
        /// the game's snack look and animation. While LoadAsync is still reading it, this finishes that load now.</summary>
        public static bool Load()
        {
            if (_bundle != null)
            {
                return PropKit.Ready;
            }

            if (_failed)
            {
                return false;
            }

            var path = BundlePath;
            // (the raid-start load not done yet: its bundle, waited for here, never a second copy of it)
            var bundle = _loading != null ? _loading.assetBundle : File.Exists(path) ? AssetBundle.LoadFromFile(path) : null;
            return Finish(bundle, path, bundle != null ? bundle.LoadAllAssets<AnimationClip>() : null);
        }

        /// <summary>The bundle read off the main thread as a raid starts (SmokeWarmup), so the first cigarette doesn't stop the game for
        /// it (Joel 2026-12-06: "upon first time smoking in raid there is a large lagspike": the 82 MB bundle was read in that frame).</summary>
        public static System.Collections.IEnumerator LoadAsync()
        {
            if (_bundle != null || _failed || _loading != null)
            {
                yield break;
            }

            var path = BundlePath;
            if (!File.Exists(path))
            {
                yield break;            // (Load says so, once)
            }

            var started = Time.realtimeSinceStartup;
            _loading = AssetBundle.LoadFromFileAsync(path);
            yield return _loading;
            if (_bundle != null || _loading == null || _loading.assetBundle == null)
            {
                yield break;            // a smoke came first and finished it (or it couldn't be read: Load says so)
            }

            var bundle = _loading.assetBundle;
            var clips = bundle.LoadAllAssetsAsync<AnimationClip>();
            yield return clips;
            var materials = bundle.LoadAllAssetsAsync<Material>();
            yield return materials;         // (PropKit.Build's own load of them is then at once)
            while (Prepared.Busy)
            {
                yield return null;          // (the textures the props are built with, being drawn on another thread)
            }

            if (_bundle != null)
            {
                yield break;
            }

            Finish(bundle, path, clips.allAssets.OfType<AnimationClip>());
            SmokerPlugin.Log.LogInfo($"Smoker: bundle read at the raid's start in {(Time.realtimeSinceStartup - started) * 1000f:0} ms (off the main thread)");
        }

        private static AssetBundle _cigars;
        private static bool _noCigars;
        private static AssetBundleCreateRequest _cigarsLoading;

        private static string CigarsPath => Path.Combine(Path.GetDirectoryName(BundlePath) ?? ".", "smoker_cigars.bundle");

        /// <summary>The cigars' clips (smoker_cigars.bundle beside the DLL), read now if LoadCigarsAsync hasn't. False without them.</summary>
        public static bool LoadCigars()
        {
            if (_cigars != null || _noCigars || !Load())
            {
                return _cigars != null;
            }

            var path = CigarsPath;
            var bundle = _cigarsLoading != null ? _cigarsLoading.assetBundle : File.Exists(path) ? AssetBundle.LoadFromFile(path) : null;
            return FinishCigars(bundle, path, bundle != null ? bundle.LoadAllAssets<AnimationClip>() : null);
        }

        /// <summary>The same off the main thread, once a pack you carry (or F12) wants cigars (SmokeWarmup).</summary>
        public static System.Collections.IEnumerator LoadCigarsAsync()
        {
            var path = CigarsPath;
            if (_cigars != null || _noCigars || _cigarsLoading != null || !Load() || !File.Exists(path))
            {
                yield break;
            }

            _cigarsLoading = AssetBundle.LoadFromFileAsync(path);
            yield return _cigarsLoading;
            if (_cigars != null || _cigarsLoading == null || _cigarsLoading.assetBundle == null)
            {
                yield break;            // a smoke came first and finished it (or it couldn't be read: LoadCigars says so)
            }

            var bundle = _cigarsLoading.assetBundle;
            var clips = bundle.LoadAllAssetsAsync<AnimationClip>();
            yield return clips;
            if (_cigars == null)
            {
                FinishCigars(bundle, path, clips.allAssets.OfType<AnimationClip>().ToArray());
            }
        }

        private static bool FinishCigars(AssetBundle bundle, string path, AnimationClip[] clips)
        {
            _cigarsLoading = null;
            _cigars = bundle;
            if (_cigars == null)
            {
                _noCigars = true;
                SmokerPlugin.Log.LogWarning($"Smoker: {path} missing or unreadable: no cigars, the pack's cigarette instead");
                return false;
            }

            foreach (var clip in clips)
            {
                Clips[clip.name] = clip;
            }

            SmokerPlugin.Log.LogInfo($"Smoker: loaded {path}: {clips.Length} clips ({string.Join(", ", clips.Select(c => c.name).OrderBy(k => k))})");
            return true;
        }

        private static bool Finish(AssetBundle bundle, string path, IEnumerable<AnimationClip> clips)
        {
            _loading = null;
            _bundle = bundle;
            if (_bundle == null)
            {
                _failed = true;
                SmokerPlugin.Log.LogWarning($"Smoker: {path} missing or unreadable, smoking keeps the snack animation.");
                return false;
            }

            foreach (var clip in clips ?? Enumerable.Empty<AnimationClip>())
            {
                Clips[clip.name] = clip;
            }

            var props = PropKit.Build(_bundle);
            _failed = !props;
            SmokerPlugin.Log.LogInfo($"Smoker: loaded {path}: props {(props ? "built" : "NOT built")}, {Clips.Count} clips ({string.Join(", ", Clips.Keys.OrderBy(k => k))})");
            return props;
        }

        /// <summary>The light-up: one of the disposable's three, or another tool's one flick or two (its _b clip, the first
        /// strike a dud). Two flicks take 0.9 s more: never for a smoke too short for it, nor for a golden cigarette (no such
        /// clip).</summary>
        public static string LightFor(string toolClip, int grip, bool golden)
        {
            if (Last)
            {
                return toolClip ?? LightClips[0];        // the last cigarette's start exists after the one-strike light-ups only
            }

            // a forced Read and Roll / Catch the Light (F12) exists after the disposable's first light-up only: never the other two,
            // or the golden fell back to Read and Toss without a word (Joel 2026-12-04: "they play the same")
            if (golden && toolClip == null && GoldenKindForced)
            {
                return LightClips[0];
            }

            var forced = SmokerPlugin.ForceLight.Value;
            var seconds = SmokerPlugin.SmokeSeconds.Value;
            var brief = seconds > 0f && seconds < 14f;
            if (toolClip == null)
            {
                if (forced != LightVariant.Auto || !brief)
                {
                    return Pick(LightClips, (int)forced - 1, ref _lastLight);
                }

                // a brief smoke: one strike only (Shield or Open)
                var single = new[] { LightClips[0], LightClips[2] };
                var last = _lastLight == 2 ? 1 : _lastLight == 0 ? 0 : -1;
                var picked = Pick(single, -1, ref last);
                _lastLight = last == 1 ? 2 : 0;
                return picked;
            }

            if (golden)
            {
                return toolClip;
            }

            // the tool's three: shielded, a dud spark first (_b), open with no shield (_o, Joel 2026-12-04: he never saw an unshielded one;
            // the tools had only the shield): forced (F12), else one of those the bundle has, never the same twice running; no dud in a brief smoke
            var kinds = new[] { "", "_b", "_o" };
            var have = Enumerable.Range(0, kinds.Length).Where(i => i == 0 || Has(SessionGrip.Clip(toolClip + kinds[i], grip))).ToList();
            var want = forced == LightVariant.Shield ? 0 : forced == LightVariant.TwoStrike ? 1 : forced == LightVariant.Open ? 2 : -1;
            int pick;
            if (want >= 0)
            {
                pick = have.Contains(want) ? want : 0;
            }
            else
            {
                var pool = have.Where(i => !(brief && i == 1) && i != _lastToolKind).ToList();
                pick = pool.Count > 0 ? pool[Random.Next(pool.Count)] : 0;
            }

            _lastToolKind = pick;
            return toolClip + kinds[pick];
        }

        private static int _lastToolKind = -1;

        /// <summary>The light-up after one of the two pack starts: the pack to the mouth (the clip as named) or the other hand
        /// pulling it out (its _pull clip, when the bundle has it). The choice is
        /// RollPackStart's: the use time needs it before the clip is picked (Ignition.PackSeconds / PullSeconds).</summary>
        public static string WithPackStart(string light)
        {
            if (Last && Has(light + LastSuffix))
            {
                return Has(light + LastSuffix + LastKind) ? light + LastSuffix + LastKind : light + LastSuffix;
            }

            return Pull && Has(light + PullSuffix) ? light + PullSuffix : light;
        }

        /// <summary>Whether the smoke now beginning takes the pack's last cigarette and the bundle has its start (the pack crumpled
        /// and thrown away): rolled with the start, before the game reads the use time.</summary>
        public static bool Last { get; private set; }

        /// <summary>Which crumple (pack.py LAST_KINDS), rolled once with the start; not the last one again.</summary>
        public static string LastKind { get; private set; } = "";

        internal static readonly string[] LastKinds = { "", "_b", "_c" }, GoldenKinds = { "", "_b", "_c" };
        private static int _lastCrumple = -1, _lastGolden = -1;

        /// <summary>One of count: the forced one (0-based; negative: none), else a random one other than the last. Pure, for tests.</summary>
        internal static int PickKind(int count, int forced, int last, System.Func<int, int> random)
        {
            if (forced >= 0 && forced < count)
            {
                return forced;
            }

            var i = random(last >= 0 && last < count ? count - 1 : count);
            return last >= 0 && last < count && i >= last ? i + 1 : i;
        }

        /// <summary>The golden light-up's sequence (golden.py KINDS), picked once it is known to be golden; the others come after the mouth
        /// start only (bundle size), so a pulled or last cigarette plays the first.</summary>
        public static string GoldenFor(string light)
        {
            var golden = light + GoldenSuffix;
            if (Last || Pull || !Has(golden + GoldenKinds[1]))
            {
                if (GoldenKindForced && SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: forced golden sequence {SmokerPlugin.ForceGoldenSequence.Value} not on {light} " +
                                             $"({(Last ? "the pack's last cigarette" : Pull ? "the pull start" : "no such clip")}): Read and Toss");
                }

                return golden;
            }

            _lastGolden = PickKind(GoldenKinds.Length, (int)SmokerPlugin.ForceGoldenSequence.Value - 1, _lastGolden, Random.Next);
            if (Has(golden + GoldenKinds[_lastGolden]))
            {
                return golden + GoldenKinds[_lastGolden];
            }

            SmokerPlugin.Log.LogWarning($"Smoker: the bundle has no {golden + GoldenKinds[_lastGolden]}: the golden plays Read and Toss");
            return golden;
        }

        /// <summary>F12 "Force golden sequence" asks for one of the two that come after the mouth start only.</summary>
        private static bool GoldenKindForced =>
            SmokerPlugin.ForceGoldenSequence != null && (int)SmokerPlugin.ForceGoldenSequence.Value - 1 > 0;

        /// <summary>The cigarettes the pack has as a smoke starts, the one taken counted (F12 "Force cigarettes left" shows another
        /// count: looks only, the pack's resource is used as always).</summary>
        public static int LeftOf(Item pack)
        {
            var forced = SmokerPlugin.ForceLeft != null ? SmokerPlugin.ForceLeft.Value : -1;
            if (forced > 0)
            {
                return forced;
            }

            return pack is FoodDrink food && food.FoodDrinkComponent != null ? PackFill.Left(food.FoodDrinkComponent.HpPercent) : PackShape.Capacity;
        }

        /// <summary>Which pack start the smoke now beginning plays.</summary>
        public static bool Pull { get; private set; }

        /// <summary>The pack RollPackStart last rolled for at the hands' setup, not yet taken by the use's start.</summary>
        private static Item _rolledFor;

        /// <summary>Rolled once per smoke, as the hands are set up (MedsController.Setup: the clip is picked there), from the pack as it
        /// is then: nothing drained yet. The game applies the item (DoMedEffect, where the use time is read) only later, at the hands'
        /// Spawn, so a roll made there was one smoke late (Joel 2026-12-04: a pack smoked to the end never crumpled; forced counts hid it,
        /// the same every time). The last cigarette always has its own start (the mouth start's, then the crumple and throw), when the
        /// bundle has it.</summary>
        public static void RollPackStart(Item pack)
        {
            _rolledFor = pack;
            Last = PackFill.IsLast(LeftOf(pack)) && Has(LightClips[0] + LastSuffix);
            var forced = SmokerPlugin.ForcePackStart != null ? SmokerPlugin.ForcePackStart.Value : PackStartChoice.Auto;
            if (Last)
            {
                _lastCrumple = PickKind(LastKinds.Length, (int)SmokerPlugin.ForceCrumple.Value - 1, _lastCrumple, Random.Next);
                LastKind = LastKinds[_lastCrumple];
            }

            Pull = !Last && (forced == PackStartChoice.Pull || (forced == PackStartChoice.Auto && Random.Next(2) == 0)) && Has(LightClips[0] + PullSuffix);
            if (Pull && GoldenKindForced && Ignition.IsGolden(pack, true))
            {
                Pull = false;           // the forced golden sequence is built after the mouth start only
            }
        }

        /// <summary>The use's start (SmokePatch): true, once, when the hands' setup already rolled for this very pack, so the use time
        /// and the clip agree; false (roll now) when it didn't (no first-person hands, an old path).</summary>
        public static bool TakeRoll(Item pack)
        {
            var mine = pack != null && ReferenceEquals(_rolledFor, pack);
            _rolledFor = null;
            return mine;
        }

        /// <summary>The light-up the hands were set up with for the smoke now starting (HandsSetup), read by the use time.</summary>
        public static string Chosen { get; set; }

        /// <summary>Clip seconds from the start of a light-up to its last strike (the one that lights: a two-strike's first is a dud):
        /// everything before it (the pack, a golden reveal, the dud) is not the smoke. -1: not known.</summary>
        public static float IgnitionAt(string clip) => LastEvent(clip, "SmokerLighterClick");

        /// <summary>The clip time of the last `name` event in a clip; -1: none (or no such clip).</summary>
        public static float LastEvent(string clip, string name)
        {
            if (clip == null || !Clips.TryGetValue(clip, out var c) || c == null)
            {
                return -1f;
            }

            var at = -1f;
            foreach (var e in c.events)
            {
                if (e.functionName == name && e.time > at)
                {
                    at = e.time;
                }
            }

            return at;
        }

        public static string Discard() => Pick(DiscardClips, (int)SmokerPlugin.ForceDiscard.Value - 1, ref _lastDiscard);

        /// <summary>A loaded clip of the set: the forced one, else a random one other than last time's. Clips missing from
        /// the bundle are skipped.</summary>
        private static string Pick(string[] set, int forced, ref int last)
        {
            var have = Enumerable.Range(0, set.Length).Where(i => Has(set[i])).ToList();
            if (have.Count == 0)
            {
                return set[0];
            }

            int pick;
            if (forced >= 0 && have.Contains(forced))
            {
                pick = forced;
            }
            else
            {
                var previous = last;
                var fresh = have.Count > 1 ? have.Where(i => i != previous).ToList() : have;
                pick = fresh[Random.Next(fresh.Count)];
            }

            last = pick;
            return set[pick];
        }

        /// <summary>The snack's controller playing ours (ClipRoles says which state gets which), one copy per combination,
        /// kept while the game keeps the controller.</summary>
        public static AnimatorOverrideController OverrideFor(RuntimeAnimatorController original, string light, string discard, string smoke, string lowered, string released = null)
        {
            var key = (original, light, discard, smoke, released);
            if (Overrides.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var ours = new Dictionary<ClipRole, string>
            {
                [ClipRole.LightUp] = light,
                [ClipRole.Smoking] = smoke,
                [ClipRole.Discard] = discard,
                [ClipRole.Lowered] = Has(lowered) ? lowered : Has(Lower) ? Lower : Abort,
                [ClipRole.Released] = Has(released) ? released : Has(lowered) ? lowered : Has(Lower) ? Lower : Abort,
                [ClipRole.Empty] = Abort,
            };
            var result = new AnimatorOverrideController(original) { name = $"{original.name}_{light}_{discard}_{smoke}" };
            var slots = new List<KeyValuePair<AnimationClip, AnimationClip>>(result.overridesCount);
            result.GetOverrides(slots);
            var swapped = new List<string>();
            for (var i = 0; i < slots.Count; i++)
            {
                var game = slots[i].Key != null ? slots[i].Key.name : "";
                if (ours.TryGetValue(ClipRoles.RoleOf(game), out var name) && Clips.TryGetValue(name, out var clip))
                {
                    slots[i] = new KeyValuePair<AnimationClip, AnimationClip>(slots[i].Key, clip);
                    swapped.Add($"{game} -> {name}");
                }
            }

            result.ApplyOverrides(slots);
            SmokerPlugin.Log.LogInfo($"Smoker: {original.name} plays {string.Join(", ", swapped)}");
            // controllers the game has since unloaded (their raid's bundles) leave dead keys: drop them as we add
            foreach (var dead in Overrides.Keys.Where(k => k.Item1 == null).ToList())
            {
                Overrides.Remove(dead);
            }

            Overrides[key] = result;
            return result;
        }
    }
}
