using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Comfort.Common;
using Diz.Jobs;
using Diz.Resources;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    internal static class CigaretteVisuals
    {
        public const string CigaretteName = "SmokerCigarette";
        public const string LighterName = "SmokerLighter";
        public const string ExhaleName = "SmokerExhale";
        private const string ObservedCigaretteName = "SmokerCigaretteTP";
        private const string ObservedExhaleName = "SmokerExhaleTP";
        private static readonly HashSet<string> OurNames = new HashSet<string>
        {
            CigaretteName, LighterName, ExhaleName, ObservedCigaretteName, ObservedExhaleName, "SmokerMatch", "SmokerMatchHunt",
            ObservedToolName, ObservedMatchName,
        };

        private const string ObservedToolName = "SmokerToolTP";
        private const string ObservedMatchName = "SmokerMatchTP";

        private static readonly Vector3 HoldPosition = new Vector3(-0.1229f, -0.0483f, -0.0169f);
        private static readonly Quaternion HoldRotation = new Quaternion(-0.6797f, -0.4748f, -0.3681f, 0.4209f);
        // the first-person clips' lighter grip in the left palm (tools/clips style_classic.LIGHTER_GRIP), for other
        // players' third-person hands (the left IK marker carries the palm's pose)
        private static readonly Vector3 LeftHoldPosition = new Vector3(-0.105f, -0.040f, 0.035f);
        private static readonly Quaternion LeftHoldRotation = new Quaternion(0f, 1f, 0f, 0f);
        private const string RightMarker = "weapon_R_IK_marker";
        private const string LeftMarker = "weapon_L_IK_marker";
        private const string CameraBone = "Camera_animated";
        private const string ItemBone = "weapon";

        private const string CigaretteCarrier = "pack_cover001";
        private const string LighterCarrier = "pack_cover00";
        private static readonly string[] PackBones = { "pack_CAT", "pack_root", CigaretteCarrier, LighterCarrier };

        private static readonly HashSet<BaseSoundPlayer> Muted = new HashSet<BaseSoundPlayer>();

        private const string CrickentBundle = "assets/content/items/barter/lighters/item_crickent.bundle";

        private static AssetBundle _bundle;
        private static bool _bundleFailed;
        private static GameObject _cigarettePrefab;
        private static GameObject _heldCigarette;      // the detailed first-person cigarette (CigaretteLook), or the bundle's
        private static Material _particleTemplate;    // the bundle's smoke material: its shader draws the tip smoke and the flame
        private static GameObject _lighterPrefab;
        private static GameObject _exhalePrefab;
        private static Vector3 _flameScale = Vector3.one;
        private static Vector3? _flamePosition;
        private static Quaternion _flameRotation = Quaternion.identity;
        private const float LighterScale = 0.75f;
        private static Mesh _crickentMesh;
        private static Material[] _crickentMaterials;
        private static bool _crickentLoading;
        private static readonly Dictionary<string, AnimationClip> Clips = new Dictionary<string, AnimationClip>();
        private static readonly Dictionary<(RuntimeAnimatorController, string, string, string), AnimatorOverrideController> Overrides =
            new Dictionary<(RuntimeAnimatorController, string, string, string), AnimatorOverrideController>();

        // the use state plays one long clip of drag/rest cycles that SmokeEvents sequences; the light-up and the
        // discard are picked per cigarette (their states start once each, a clear boundary)
        // the smoking library per grip (GripChoice 1..3): each holds the cigarette its own way all smoke long
        private static readonly string[] SmokeClips = { "smoker_smoke_1", "smoker_smoke_pinch", "smoker_smoke_cupped" };
        private static readonly SessionGrip Grips = new SessionGrip(new System.Random());
        private static readonly string[] LightClips = { "smoker_start", "smoker_start_b", "smoker_start_c" };  // LightVariant 1..3
        private static readonly string[] DiscardClips = { "smoker_flick", "smoker_flick_b", "smoker_flick_c" };  // DiscardVariant 1..3
        private static readonly System.Random Random = new System.Random();
        private static int _lastLight = -1, _lastDiscard = -1;

        public static void Patch(Harmony harmony)
        {
            var setup = AccessTools.Method(typeof(Player.MedsController), "Setup");
            if (setup == null)
            {
                SmokerPlugin.Log.LogWarning("Smoker: MedsController.Setup not found, smoking keeps the placeholder animation.");
                return;
            }

            harmony.Patch(setup.MakeGenericMethod(typeof(Player.MedsController)),
                prefix: new HarmonyMethod(typeof(CigaretteVisuals), nameof(SetupPrefix)));

            foreach (var name in new[] { "SoundEventHandler", "SoundAtPointEventHandler", "EventReceiver" })
            {
                var method = AccessTools.Method(typeof(BaseSoundPlayer), name, new[] { typeof(string) });
                if (method != null)
                {
                    harmony.Patch(method, prefix: new HarmonyMethod(typeof(CigaretteVisuals), nameof(MutePrefix)));
                }
                else
                {
                    SmokerPlugin.Log.LogWarning($"Smoker: BaseSoundPlayer.{name} not found, the snack's sounds may play while smoking");
                }
            }
        }

        private static bool MutePrefix(BaseSoundPlayer __instance) => !Muted.Contains(__instance);

        /// <summary>Mutes the snack's sound player while it smokes. Players destroyed with their raid's hands prefabs are
        /// dropped here: only a reuse for a real snack removed an entry, so the set grew by one dead entry per raid.</summary>
        private static void Mute(BaseSoundPlayer sound)
        {
            Muted.RemoveWhere(s => s == null);
            Muted.Add(sound);
        }

        private static readonly HashSet<Type> Hooked = new HashSet<Type>();
        private static bool _observedLogged;

        private static void SetupPrefix(Player.MedsController controller, Player player, Item item)
        {
            try
            {
                if (controller != null && Hooked.Add(controller.GetType()))
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: meds/food setup hook active ({controller.GetType().Name})");
                }

                var prefab = controller != null && controller._controllerObject != null ? controller._controllerObject.GetComponent<WeaponPrefab>() : null;
                var instance = prefab != null ? prefab._objectInstance : null;
                var animator = instance != null ? instance.GetComponent<Animator>() : null;
                if (animator == null)
                {
                    if (SmokePatch.IsPack(item))
                    {
                        SmokerPlugin.Log.LogWarning($"Smoker: no hands animator for {item.TemplateId} (prefab {prefab != null}, instance {instance != null})");
                    }

                    return;
                }

                var pack = SmokePatch.IsPack(item) && player != null && LoadBundle();
                if (pack && player.IsYourPlayer)
                {
                    Apply(controller, prefab, instance, animator, player);
                }
                else
                {
                    Restore(prefab, instance, animator, player);
                    if (pack)
                    {
                        ApplyObserved(controller, prefab, instance, player);
                    }
                }
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogError($"Smoker: could not set up the smoking visuals: {ex}");
            }
        }

        private static void Apply(Player.MedsController controller, WeaponPrefab prefab, GameObject instance, Animator animator, Player player)
        {
            var cigaretteCarrier = Find(instance.transform, CigaretteCarrier);
            var lighterCarrier = Find(instance.transform, LighterCarrier);
            if (cigaretteCarrier == null || lighterCarrier == null)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: {CigaretteCarrier}/{LighterCarrier} not found in {instance.name}, keeping the snack's look");
                return;
            }

            Discard(instance, name => name == ObservedCigaretteName || name == ObservedExhaleName || name == ObservedToolName);
            var observed = instance.GetComponent<ObservedSmoke>();
            if (observed != null)
            {
                observed.enabled = false;
            }

            var events = instance.GetComponent<SmokeEvents>() ?? instance.AddComponent<SmokeEvents>();
            events.RememberPack(PackBones.Select(name => Find(instance.transform, name)));

            var cigarette = Attach(instance, cigaretteCarrier, _heldCigarette != null ? _heldCigarette : _cigarettePrefab, CigaretteName, true);
            var lighter = _lighterPrefab != null ? Attach(instance, lighterCarrier, _lighterPrefab, LighterName, true) : null;
            if (lighter != null)
            {
                AddLighterModel(lighter);
            }

            var head = Find(instance.transform, CameraBone);
            var exhale = head != null && _exhalePrefab != null ? Attach(instance, head, _exhalePrefab, ExhaleName, false) : null;
            SetItemMeshes(instance, false);

            // the brand from the pack, the ignition tool from the inventory (both derived: other players' clients arrive
            // at the same ones), each dressed on the reused cigarette and lighter objects
            var opaque = OpaqueMaterial();
            var brand = Ignition.BrandOf(controller.Item, true);
            // a forced brand (F12 testing) shows that brand's own cigarette, not the variant's art
            var variant = SmokerPlugin.ForceBrand.Value == BrandChoice.Auto && controller.Item != null
                ? Backend.VariantOf(controller.Item.TemplateId.ToString()) : null;
            var seed = SeedOf(controller.Item);
            var wear = WearOf(seed);
            ToolLook.ApplyBrand(cigarette, brand, variant, opaque, wear);
            var golden = Ignition.IsGolden(controller.Item, true);
            ToolLook.ApplyGolden(cigarette, golden, opaque, wear);
            events.Seed = seed;
            var (tool, why) = Ignition.Choose(player, true);
            var toolClip = Ignition.LightClip(tool);
            if (toolClip != null && !Clips.ContainsKey(toolClip))
            {
                SmokerPlugin.Log.LogWarning($"Smoker: {toolClip} isn't in the bundle, lighting with the disposable lighter");
                tool = Tool.Disposable;
                toolClip = null;
            }

            var rig = lighter != null ? ToolLook.Dress(lighter, tool, opaque, _flamePosition.HasValue ? _flamePosition.Value * LighterScale : Vector3.zero) : null;
            if (tool != Tool.Disposable && !Ignition.IsMatch(tool) && rig == null)
            {
                tool = Tool.Disposable;
                toolClip = null;
            }

            events.Tool = tool;
            events.ToolRig = rig;
            events.Brand = brand;
            events.Golden = golden;
            events.OpaqueTemplate = opaque;
            events.Lighter = lighter;
            events.Exhale = exhale != null ? exhale.GetComponent<ParticleSystem>() : null;
            events.Flame = lighter != null ? lighter.Find("Flame") : null;
            events.FlameScale = _flameScale;
            events.FlameRotation = _flameRotation;
            events.Cigarette = cigarette;
            events.CigaretteTemplate = _heldCigarette != null ? _heldCigarette.transform : _cigarettePrefab != null ? _cigarettePrefab.transform : null;
            events.ParticleTemplate = _particleTemplate;
            events.RightHand = player != null && player.PlayerBones != null ? player.PlayerBones.RightPalm : null;
            events.LeftHand = player != null && player.PlayerBones != null ? player.PlayerBones.LeftPalm : null;
            events.RightMarker = Find(instance.transform, RightMarker);
            events.LeftMarker = Find(instance.transform, LeftMarker);
            events.Head = player != null && player.ProceduralWeaponAnimation != null && player.ProceduralWeaponAnimation.HandsContainer != null
                ? player.ProceduralWeaponAnimation.HandsContainer.CameraTransform
                : null;
            events.View = player != null ? player.ProceduralWeaponAnimation : null;
            events.Owner = player;
            events.Controller = controller;
            events.Prefab = prefab;
            var grip = Grips.For(Ignition.CigaretteKey(controller.Item), (int)SmokerPlugin.ForceGrip.Value - 1, Ignition.IsMatch(tool));
            if (grip != 0 && (!Clips.ContainsKey(SmokeClips[grip]) || !Clips.ContainsKey(SessionGrip.Clip(toolClip ?? LightClips[0], grip))))
            {
                SmokerPlugin.Log.LogWarning($"Smoker: the bundle has no {SessionGrip.Clip(toolClip ?? LightClips[0], grip)}: holding it in the V");
                grip = 0;
            }

            events.SmokeClipName = SmokeClips[grip];
            events.Grip = grip;
            events.Armed = ArmedSmoke.IsPlanned(controller.Item);
            events.BeginSmoke();
            if (cigarette == null)
            {
                return;
            }

            var sound = prefab.GetComponent<BaseSoundPlayer>();
            if (sound != null)
            {
                Mute(sound);
            }

            events.Measure(player, cigarette, lighter, Find(instance.transform, RightMarker), Find(instance.transform, LeftMarker));

            var original = prefab.AnimatorController;
            if (original != null)
            {
                // the disposable lighter has three ways to light up; every other tool its own sequence
                var light = LightFor(toolClip, grip, golden);
                // the golden cigarette: the same light-up with the reveal and twirl in it (played once, as the light-up is)
                light = SessionGrip.Clip(light, grip);
                if (golden && Clips.ContainsKey(light + "_goldencig"))
                {
                    light += "_goldencig";
                }
                var discard = SessionGrip.Clip(Pick(DiscardClips, (int)SmokerPlugin.ForceDiscard.Value - 1, ref _lastDiscard), grip);
                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: a {(golden ? "GOLDEN " : "")}{brand} cigarette, lit with the {tool} ({why}): {light}; held {events.SmokeClipName}; ends with {discard}");
                }

                SwapController(prefab, animator, OverrideFor(original, light, discard, events.SmokeClipName, SessionGrip.Clip("smoker_lower", grip)), player);
            }
        }

        private static void ApplyObserved(Player.MedsController controller, WeaponPrefab prefab, GameObject instance, Player player)
        {
            var hand = Find(instance.transform, RightMarker);
            if (hand == null)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: {RightMarker} not found in {instance.name}, other players' smoke keeps the snack's look");
                return;
            }

            if (!_observedLogged)
            {
                _observedLogged = true;
                SmokerPlugin.Log.LogInfo($"Smoker: showing {player.Profile?.Nickname ?? "another player"}'s smoke ({controller.GetType().Name})");
            }

            // the same detailed cigarette as in first person, in the brand of the pack this player is smoking
            var cigarette = Attach(instance, hand, _heldCigarette != null ? _heldCigarette : _cigarettePrefab, ObservedCigaretteName, false);
            cigarette.localPosition = HoldPosition;
            cigarette.localRotation = HoldRotation;
            var opaque = OpaqueMaterial();
            var brand = Ignition.BrandOf(controller.Item, false);
            ToolLook.ApplyBrand(cigarette, brand, controller.Item != null ? Backend.VariantOf(controller.Item.TemplateId.ToString()) : null, opaque,
                WearOf(SeedOf(controller.Item)));
            ToolLook.ApplyGolden(cigarette, Ignition.IsGolden(controller.Item, false), opaque, WearOf(SeedOf(controller.Item)));

            // the ignition tool this player carries (the same derivation as on their own client), in the left hand for
            // the light-up; for matches the box, and a match in the right hand
            var (tool, _) = Ignition.Choose(player, false);
            Transform toolProp = null;
            ToolLook.Rig rig = null;
            var left = Find(instance.transform, LeftMarker);
            if (left != null && _lighterPrefab != null)
            {
                toolProp = Attach(instance, left, _lighterPrefab, ObservedToolName, false);
                toolProp.localPosition = LeftHoldPosition;
                toolProp.localRotation = LeftHoldRotation;
                AddLighterModel(toolProp);
                rig = ToolLook.Dress(toolProp, tool, opaque, _flamePosition.HasValue ? _flamePosition.Value * LighterScale : Vector3.zero);
                toolProp.gameObject.SetActive(false);
            }

            Transform match = null;
            if (Ignition.IsMatch(tool) && opaque != null)
            {
                match = ToolLook.Match(hand, tool == Tool.HuntingMatches, opaque, _particleTemplate);
                match.localPosition = HoldPosition + new Vector3(0.004f, -0.006f, 0.0f);
                match.localRotation = HoldRotation * Quaternion.Euler(0f, 25f, 0f);
            }
            var exhale = _exhalePrefab != null ? Attach(instance, instance.transform, _exhalePrefab, ObservedExhaleName, false) : null;
            SetItemMeshes(instance, false);

            var sound = prefab.GetComponent<BaseSoundPlayer>();
            if (sound != null)
            {
                Mute(sound);
            }

            var ember = cigarette.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Ember");
            var smoke = instance.GetComponent<ObservedSmoke>() ?? instance.AddComponent<ObservedSmoke>();
            smoke.Cigarette = cigarette;
            smoke.Ember = ember != null ? ember.gameObject : null;
            smoke.Exhale = exhale != null ? exhale.GetComponent<ParticleSystem>() : null;
            smoke.Owner = player;
            smoke.Controller = controller;
            smoke.Prefab = prefab;
            smoke.Tool = tool;
            smoke.ToolProp = toolProp;
            smoke.ToolRig = rig;
            smoke.Match = match;
            smoke.ParticleTemplate = _particleTemplate;
            smoke.BeginSmoke();
        }

        /// <summary>The bundle cigarette's paper material: an opaque Standard material the bundle ships, cloned for every
        /// procedural prop (brands, tools, matches).</summary>
        private static Material OpaqueMaterial() =>
            _cigarettePrefab != null ? _cigarettePrefab.transform.Find("Paper")?.GetComponent<Renderer>()?.sharedMaterial : null;

        /// <summary>This cigarette's look, from its pack and number: the same when it is put out and lit again, and on every client.</summary>
        private static uint SeedOf(Item pack)
        {
            var key = Ignition.CigaretteKey(pack);
            return key != null ? CigaretteArt.WearSeed(key) : (uint)Random.Next();
        }

        private static int WearOf(uint seed) =>
            SmokerPlugin.ForceWear.Value >= 0 ? SmokerPlugin.ForceWear.Value : (int)(seed % CigaretteArt.WearVariants);

        private static int Discard(GameObject instance, Func<string, bool> which)
        {
            var found = instance.GetComponentsInChildren<Transform>(true).Where(t => which(t.name)).ToList();
            foreach (var t in found)
            {
                t.gameObject.SetActive(false);
                t.SetParent(null, false);
                UnityEngine.Object.Destroy(t.gameObject);
            }

            return found.Count;
        }

        private static Transform Attach(GameObject instance, Transform parent, GameObject prefab, string name, bool onCarrier)
        {
            var child = parent.Find(name);
            if (child == null)
            {
                child = UnityEngine.Object.Instantiate(prefab, parent, false).transform;
                child.name = name;
                MatchItemLook(instance, child.gameObject);
            }

            if (onCarrier)
            {
                child.localPosition = Vector3.zero;
                child.localRotation = Quaternion.identity;
            }

            child.gameObject.SetActive(true);
            return child;
        }

        private static void Restore(WeaponPrefab prefab, GameObject instance, Animator animator, Player player)
        {
            var sound = prefab.GetComponent<BaseSoundPlayer>();
            if (sound != null)
            {
                Muted.Remove(sound);
            }

            if (Discard(instance, OurNames.Contains) == 0)
            {
                return;
            }

            var events = instance.GetComponent<SmokeEvents>();
            if (events != null)
            {
                events.RestorePack();
                events.enabled = false;
            }

            var observed = instance.GetComponent<ObservedSmoke>();
            if (observed != null)
            {
                observed.enabled = false;
            }

            SetItemMeshes(instance, true);
            if (prefab.AnimatorController != null)
            {
                SwapController(prefab, animator, prefab.AnimatorController, player);
            }
        }

        private static void SwapController(WeaponPrefab prefab, Animator animator, RuntimeAnimatorController controller, Player player)
        {
            if (animator.runtimeAnimatorController == controller)
            {
                return;
            }

            animator.runtimeAnimatorController = controller;
            if (player != null)
            {
                prefab.RebindAnimator(player);
            }
            else
            {
                animator.Rebind();
            }
        }

        private static void MatchItemLook(GameObject instance, GameObject model)
        {
            var itemBone = Find(instance.transform, ItemBone);
            var reference = itemBone != null ? itemBone.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => !IsOurs(r.transform)) : null;
            foreach (var transform in model.GetComponentsInChildren<Transform>(true))
            {
                if (reference != null)
                {
                    transform.gameObject.layer = reference.gameObject.layer;
                }
            }

            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer)
                {
                    continue;
                }

                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null || material.shader.isSupported)
                    {
                        continue;
                    }

                    var fallback = reference != null && reference.sharedMaterial != null ? reference.sharedMaterial.shader : null;
                    SmokerPlugin.Log.LogWarning($"Smoker: shader {material.shader.name} unsupported on {renderer.name}, using {fallback?.name ?? "none"}");
                    if (fallback != null)
                    {
                        var texture = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
                        var color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                        material.shader = fallback;
                        if (texture != null && material.HasProperty("_MainTex"))
                        {
                            material.SetTexture("_MainTex", texture);
                        }

                        if (material.HasProperty("_Color"))
                        {
                            material.SetColor("_Color", color);
                        }
                    }
                }
            }

            if (!SmokerPlugin.DebugLog.Value)
            {
                return;
            }

            SmokerPlugin.Log.LogInfo($"Smoker: {model.name} on layer {model.layer}, shaders " +
                string.Join(", ", model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null)
                    .Select(m => m.shader.name).Distinct()));
        }

        private static void SetItemMeshes(GameObject instance, bool visible)
        {
            var item = Find(instance.transform, ItemBone);
            if (item == null)
            {
                return;
            }

            foreach (var renderer in item.GetComponentsInChildren<Renderer>(true))
            {
                if (!IsOurs(renderer.transform))
                {
                    renderer.enabled = visible;
                }
            }
        }

        private static bool IsOurs(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                if (OurNames.Contains(t.name))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A loaded clip of the set: the forced one, else a random one other than last time's. Clips missing
        /// from the bundle are skipped (the first of each set is the base clip and always there).</summary>
        private static bool _lastDouble;

        /// <summary>The light-up: the disposable's three, or the other lighter's one flick or two (its _b clip: the first a dud).
        /// Two flicks take 0.9 s more: never picked for a smoke too short for it, and not for a golden cigarette on a metal
        /// lighter (no such clip).</summary>
        private static string LightFor(string toolClip, int grip, bool golden)
        {
            var forced = SmokerPlugin.ForceLight.Value;
            var seconds = SmokerPlugin.SmokeSeconds.Value;
            var brief = seconds > 0f && seconds < 14f;
            if (toolClip == null)
            {
                if (forced != LightVariant.Auto || !brief)
                {
                    return Pick(LightClips, (int)forced - 1, ref _lastLight);
                }

                var single = new[] { LightClips[0], LightClips[2] };
                var last = _lastLight == 2 ? 1 : _lastLight == 0 ? 0 : -1;
                var picked = Pick(single, -1, ref last);
                _lastLight = last == 1 ? 2 : 0;
                return picked;
            }

            if (golden || !Clips.ContainsKey(SessionGrip.Clip(toolClip + "_b", grip)))
            {
                return toolClip;
            }

            var two = forced == LightVariant.Auto ? !brief && !_lastDouble && Random.Next(2) == 0 : forced == LightVariant.TwoStrike;
            _lastDouble = two;
            return two ? toolClip + "_b" : toolClip;
        }

        private static string Pick(string[] set, int forced, ref int last)
        {
            var have = Enumerable.Range(0, set.Length).Where(i => Clips.ContainsKey(set[i])).ToList();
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

        private static AnimatorOverrideController OverrideFor(RuntimeAnimatorController original, string light, string discard, string smoke, string lowered)
        {
            if (Overrides.TryGetValue((original, light, discard, smoke), out var cached))
            {
                return cached;
            }

            var result = new AnimatorOverrideController(original) { name = $"{original.name}_{light}_{discard}_{smoke}" };
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(result.overridesCount);
            result.GetOverrides(pairs);
            var replaced = new List<string>();
            for (var i = 0; i < pairs.Count; i++)
            {
                var name = pairs[i].Key != null ? pairs[i].Key.name : "";
                if (name.Contains("_3rd") || !name.StartsWith("item_"))
                {
                    continue;
                }

                // abort_1 plays in ABORT 0 (a cancelled light-up), abort_2 in ABORT 1 (a cancelled smoke, or the use ending
                // before any discard): the hands lowered from the relaxed pose, cigarette in the fingers. abort_3 plays
                // in ABORT 2, after the discard: the hands already down, empty.
                var lower = Clips.ContainsKey(lowered) ? lowered : Clips.ContainsKey("smoker_lower") ? "smoker_lower" : "smoker_abort";
                var ours = name.EndsWith("_use_1") ? smoke
                    : name.EndsWith("_use_2") ? discard
                    : name.EndsWith("_start") ? light
                    : name.EndsWith("_abort_3") ? "smoker_abort"
                    : name.Contains("_abort") ? lower
                    : null;
                if (ours != null && Clips.TryGetValue(ours, out var clip))
                {
                    pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, clip);
                    replaced.Add($"{name} -> {ours}");
                }
            }

            result.ApplyOverrides(pairs);
            SmokerPlugin.Log.LogInfo($"Smoker: smoking animation set up on {original.name}: {string.Join(", ", replaced)}");
            // entries for a controller the game has since unloaded (its raid's bundles) are dead: drop them as we add
            foreach (var dead in Overrides.Keys.Where(k => k.Item1 == null).ToList())
            {
                Overrides.Remove(dead);
            }

            Overrides[(original, light, discard, smoke)] = result;
            return result;
        }

        private static bool LoadBundle()
        {
            if (_bundle != null)
            {
                return true;
            }

            if (_bundleFailed)
            {
                return false;
            }

            var path = Path.Combine(Path.GetDirectoryName(typeof(SmokerPlugin).Assembly.Location) ?? ".", "smoker.bundle");
            _bundle = File.Exists(path) ? AssetBundle.LoadFromFile(path) : null;
            if (_bundle == null)
            {
                _bundleFailed = true;
                SmokerPlugin.Log.LogWarning($"Smoker: {path} missing or unreadable, smoking keeps the placeholder animation.");
                return false;
            }

            var prefabs = _bundle.LoadAllAssets<GameObject>();
            _cigarettePrefab = prefabs.FirstOrDefault(g => g.name == CigaretteName);
            _lighterPrefab = prefabs.FirstOrDefault(g => g.name == LighterName);
            _exhalePrefab = prefabs.FirstOrDefault(g => g.name == ExhaleName);
            _particleTemplate = _exhalePrefab != null ? _exhalePrefab.GetComponent<ParticleSystemRenderer>()?.sharedMaterial : null;
            _heldCigarette = _cigarettePrefab != null ? CigaretteLook.BuildCigarette(_cigarettePrefab) : null;
            var flame = _lighterPrefab != null ? _lighterPrefab.transform.Find("Flame") : null;
            _flameScale = flame != null ? flame.localScale : Vector3.one;
            _flamePosition = flame != null ? flame.localPosition : (Vector3?)null;
            _flameRotation = flame != null ? flame.localRotation : Quaternion.identity;
            foreach (var clip in _bundle.LoadAllAssets<AnimationClip>())
            {
                Clips[clip.name] = clip;
            }

            SmokerPlugin.Log.LogInfo($"Smoker: loaded {path} (cigarette {(_cigarettePrefab != null ? "ok" : "MISSING")}, " +
                                       $"lighter {(_lighterPrefab != null ? "ok" : "MISSING")}, " +
                                       $"exhale {(_exhalePrefab != null ? "ok" : "MISSING")}, " +
                                       $"clips {string.Join(", ", Clips.Keys)})");
            return _cigarettePrefab != null;
        }

        public static async void PreloadLighter()
        {
            if (_crickentMesh != null || _crickentLoading)
            {
                return;
            }

            if (!Singleton<ObjectsFactory>.Instantiated)
            {
                SmokerPlugin.Log.LogWarning("Smoker: the game's object factory isn't up, the light-up shows only the flame");
                return;
            }

            _crickentLoading = true;
            try
            {
                await Singleton<ObjectsFactory>.Instance.LoadBundlesAndCreatePools(ObjectsFactory.PoolsCategory.Raid, ObjectsFactory.AssemblyType.Local,
                    new[] { new ResourceKey { path = CrickentBundle } }, JobYieldPriority.General, null, ObjectsFactory.DefaultCancellationToken);
                var prefab = Singleton<IEasyAssets>.Instance.GetAsset<GameObject>(CrickentBundle);
                var renderer = prefab != null
                    ? prefab.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.GetComponent<MeshFilter>()?.sharedMesh != null)
                    : null;
                if (renderer != null)
                {
                    _crickentMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    _crickentMaterials = renderer.sharedMaterials;
                }

                SmokerPlugin.Log.LogInfo($"Smoker: Crickent lighter model {(renderer != null ? "loaded" : "not found")}");
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: could not load the Crickent lighter, the light-up shows only the flame: {ex.Message}");
            }
            finally
            {
                _crickentLoading = false;
            }
        }

        // the ignition tools' item bundles: their prefabs' materials dress the tools' parts (GameParts, ToolLook.BuildGame)
        private static readonly (Tool Tool, string Bundle)[] ToolBundles =
        {
            (Tool.Zibbo, "assets/content/items/barter/lighters/item_zibbo.bundle"),
            (Tool.GoldZibbo, "assets/content/items/barter/lighters/item_zibbo_gold.bundle"),
            (Tool.SurvL, "assets/content/items/barter/item_barter_flammable_survlighter/item_barter_flammable_survlighter.bundle"),
            (Tool.Matches, "assets/content/items/barter/matches/item_matches.bundle"),
            (Tool.HuntingMatches, "assets/content/items/barter/item_barter_flammable_huntermatches/item_barter_flammable_huntermatches.bundle"),
        };

        private static bool _toolsLoading;

        /// <summary>Loads the ignition tools' item bundles (the game's own loader, as for the Crickent) and keeps each prefab's
        /// LOD0 materials for ToolLook: the tools are then the game's models with the game's materials (shaders, normal and
        /// specular maps), shared, never modified. Until (or unless) this finishes the tools are the procedural models.</summary>
        public static async void PreloadTools()
        {
            // the golden cigarette's maps (a worker thread, once a session): ready before one is ever smoked
            CigaretteArt.PrewarmGold();
            CigaretteArt.PrewarmWear();
            // the bundles load into the Raid pools, which the game unloads after the raid: their materials are destroyed
            // then (Unity-null). Forget those, or every tool stayed procedural for the rest of the session (GameReady saw
            // the dead material and fell back; this method saw the key and never reloaded)
            foreach (var dead in ToolLook.GameMaterials.Where(kv => kv.Value == null || kv.Value.Length == 0 || kv.Value[0] == null)
                         .Select(kv => kv.Key).ToList())
            {
                ToolLook.GameMaterials.Remove(dead);
            }

            if (_toolsLoading || !GameParts.Available || ToolBundles.All(b => ToolLook.GameMaterials.ContainsKey(b.Tool)))
            {
                return;
            }

            if (!Singleton<ObjectsFactory>.Instantiated)
            {
                return;
            }

            _toolsLoading = true;
            try
            {
                var keys = ToolBundles.Where(b => !ToolLook.GameMaterials.ContainsKey(b.Tool)).Select(b => new ResourceKey { path = b.Bundle }).ToArray();
                await Singleton<ObjectsFactory>.Instance.LoadBundlesAndCreatePools(ObjectsFactory.PoolsCategory.Raid, ObjectsFactory.AssemblyType.Local,
                    keys, JobYieldPriority.General, null, ObjectsFactory.DefaultCancellationToken);
                var found = new List<string>();
                foreach (var (tool, bundle) in ToolBundles)
                {
                    var prefab = Singleton<IEasyAssets>.Instance.GetAsset<GameObject>(bundle);
                    var renderer = prefab != null
                        ? prefab.GetComponentsInChildren<MeshRenderer>(true)
                            .Where(r => r.GetComponent<MeshFilter>()?.sharedMesh != null && r.gameObject.layer != 18
                                        && r.name.IndexOf("collid", StringComparison.OrdinalIgnoreCase) < 0
                                        && r.name.IndexOf("colid", StringComparison.OrdinalIgnoreCase) < 0)
                            .OrderByDescending(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount)
                            .FirstOrDefault()
                        : null;
                    if (renderer != null && renderer.sharedMaterials.Length > 0 && renderer.sharedMaterials[0] != null)
                    {
                        ToolLook.GameMaterials[tool] = renderer.sharedMaterials;
                        found.Add($"{tool} ({string.Join("/", renderer.sharedMaterials.Select(m => m != null ? m.shader.name : "none"))})");
                    }
                }

                SmokerPlugin.Log.LogInfo($"Smoker: ignition tools from the game's models: {(found.Count > 0 ? string.Join(", ", found) : "none found")}");
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: could not load the tools' game models, they stay procedural: {ex.Message}");
            }
            finally
            {
                _toolsLoading = false;
            }
        }

        /// <summary>The lighter in the left hand: the detailed model (CigaretteLook), or the game's Crickent loot model if
        /// that can't be built.</summary>
        private static void AddLighterModel(Transform lighter)
        {
            var flame = lighter.Find("Flame");
            if (flame != null && _flamePosition.HasValue)
            {
                flame.localPosition = _flamePosition.Value * LighterScale;
            }

            var model = lighter.Find("Model");
            if (model == null)
            {
                model = new GameObject("Model").transform;
                model.SetParent(lighter, false);
                model.gameObject.layer = lighter.gameObject.layer;
                model.gameObject.AddComponent<MeshFilter>();
                model.gameObject.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            model.localScale = Vector3.one * LighterScale;
            var opaque = _cigarettePrefab != null ? _cigarettePrefab.transform.Find("Paper")?.GetComponent<Renderer>()?.sharedMaterial : null;
            if (opaque != null && CigaretteLook.DressLighter(model, opaque))
            {
                return;
            }

            if (_crickentMesh == null)
            {
                PreloadLighter();
            }

            AddCrickent(lighter);
        }

        private static void AddCrickent(Transform lighter)
        {
            // The game's Crickent loot model is 11.3 cm tall; in the hand it is a real-size 8.5 cm lighter, so the fist
            // closes around it and the flame clears the fingers (fitted in tools/clips). The flame sits on the scaled
            // nozzle whether or not the model has loaded yet.
            var flame = lighter.Find("Flame");
            if (flame != null && _flamePosition.HasValue)
            {
                flame.localPosition = _flamePosition.Value * LighterScale;
            }

            if (_crickentMesh == null)
            {
                return;
            }

            var model = lighter.Find("Model");
            if (model == null)
            {
                model = new GameObject("Model").transform;
                model.SetParent(lighter, false);
                model.gameObject.layer = lighter.gameObject.layer;
                model.gameObject.AddComponent<MeshFilter>();
                model.gameObject.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            model.localScale = Vector3.one * LighterScale;
            var filter = model.GetComponent<MeshFilter>();
            if (filter.sharedMesh != _crickentMesh)
            {
                filter.sharedMesh = _crickentMesh;
                model.GetComponent<MeshRenderer>().sharedMaterials = _crickentMaterials;
            }
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                var found = Find(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
