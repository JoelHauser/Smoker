using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A pack is used like the game's beef snack (its server item says so): the game builds the snack's hands prefab
    /// and controller. Just before the meds controller sets that prefab up, this dresses it for a smoke: the props on the
    /// pack's carrier bones, the snack's mesh hidden and its sounds muted, SmokeEvents driving our clips through an override
    /// controller. Another player smoking gets the third-person version (ObservedSmoke). Any other item on a pooled prefab
    /// we dressed gets it back as it was.</summary>
    internal static class HandsSetup
    {
        // our objects on a hands prefab, first and third person
        private const string ObservedCigarette = "SmokerCigaretteTP";
        private const string ObservedExhale = "SmokerExhaleTP";
        private const string ObservedTool = "SmokerToolTP";
        private static readonly HashSet<string> Ours = new HashSet<string>
        {
            PropLayout.Cigarette, PropLayout.Lighter, PropLayout.Exhale, ObservedCigarette, ObservedExhale, ObservedTool,
            PackModel.Name, CigarBoxModel.Name,
        };

        // the snack prefab's bones: the props ride its pack carriers, which our clips animate
        private const string CigaretteCarrier = "pack_cover001";
        private const string LighterCarrier = "pack_cover00";
        private static readonly string[] PackBones = { "pack_CAT", "pack_root", CigaretteCarrier, LighterCarrier };
        private const string RightMarker = "weapon_R_IK_marker";
        private const string LeftMarker = "weapon_L_IK_marker";
        private const string CameraBone = "Camera_animated";
        private const string ItemBone = "weapon";

        // third person: the cigarette in the right hand's IK marker frame; the tool in the left palm the way the
        // first-person clips hold it (tools/clips style_classic.LIGHTER_GRIP)
        private static readonly Vector3 HoldPosition = new Vector3 { x = -0.1229f, y = -0.0483f, z = -0.0169f };
        private static readonly Quaternion HoldRotation = new Quaternion(-0.6797f, -0.4748f, -0.3681f, 0.4209f);
        private static readonly Vector3 LeftHoldPosition = new Vector3 { x = -0.105f, y = -0.040f, z = 0.035f };
        private static readonly Quaternion LeftHoldRotation = new Quaternion(0f, 1f, 0f, 0f);

        private static readonly SessionGrip Grips = new SessionGrip(new System.Random());
        private static readonly System.Random Random = new System.Random();
        private static readonly HashSet<Type> SeenControllers = new HashSet<Type>();
        private static bool _thirdPersonLogged;

        public static void Patch()
        {
            var setup = AccessTools.Method(typeof(Player.MedsController), "Setup");
            if (setup == null)
            {
                SmokerPlugin.Logger.LogWarning("Smoker: MedsController.Setup not found, smoking keeps the snack animation.");
                return;
            }

            // SPT 5: Setup<T> is generic, and Harmony on an IL2CPP generic instantiation may refuse or never fire. Both hooks go in:
            // the Setup prefix where it works, and MedsController.Spawn (the controller's first non-generic call, before the hands
            // animation starts) for a controller Setup's prefix never saw.
            try
            {
                new SetupPatch(setup.MakeGenericMethod(typeof(Player.MedsController))).Enable();
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: MedsController.Setup<T> can't be patched here ({ex.Message}); the hands are set up at Spawn");
            }

            var spawn = AccessTools.DeclaredMethod(typeof(Player.MedsController), nameof(Player.MedsController.Spawn));
            if (spawn != null)
            {
                new SpawnPatch(spawn).TryEnable();
            }
            else if (_setupHooked == false)
            {
                SmokerPlugin.Logger.LogWarning("Smoker: MedsController.Spawn not found: if Setup<T> isn't patched either, smoking keeps the snack animation");
            }

            SnackSounds.Patch();
        }

        /// <summary>MedsController.Setup&lt;MedsController&gt; (SPT 5: ModulePatch, one class per target).</summary>
        private sealed class SetupPatch : SmokerTargetPatch
        {
            internal SetupPatch(MethodBase target) : base(target)
            {
            }

            [PatchPrefix]
            private static void Prefix(Player.MedsController controller, Player player, Item item) => BeforeSetup(controller, player, item);
        }

        /// <summary>MedsController.Spawn.</summary>
        private sealed class SpawnPatch : SmokerTargetPatch
        {
            internal SpawnPatch(MethodBase target) : base(target)
            {
            }

            [PatchPrefix]
            private static void Prefix(Player.MedsController __instance) => BeforeSpawn(__instance);
        }

        private static IntPtr _lastSetUp;
        private static bool _setupHooked, _spawnLogged;

        private static void BeforeSpawn(Player.MedsController __instance)
        {
            if (__instance == null || __instance.Pointer == _lastSetUp)
            {
                return;          // Setup's prefix has already dressed this one
            }

            if (!_spawnLogged)
            {
                _spawnLogged = true;
                SmokerPlugin.Logger.LogInfo("Smoker: hands set up at MedsController.Spawn (the Setup<T> prefix didn't run)");
            }

            BeforeSetup(__instance, __instance._player, __instance.Item);
        }

        /// <summary>MedsController.Setup's prefix: the hands prefab the game is about to set up, dressed for a smoke or put
        /// back for anything else.</summary>
        private static void BeforeSetup(Player.MedsController controller, Player player, Item item)
        {
            try
            {
                _setupHooked = true;
                _lastSetUp = controller != null ? controller.Pointer : IntPtr.Zero;
                if (controller != null && SeenControllers.Add(controller.GetType()))
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: watching {controller.GetType().Name} set up hands for food and meds");
                }

                var prefab = controller != null && controller._controllerObject != null ? controller._controllerObject.GetComponent<WeaponPrefab>() : null;
                var instance = prefab != null ? prefab._objectInstance : null;
                var animator = instance != null ? instance.GetComponent<Animator>() : null;
                var pack = SmokePatch.IsPack(item);
                // (a pooled prefab the Overall tab's character last held: its preview driver never runs on real hands)
                var preview = instance != null ? instance.GetComponent<PreviewSmoke>() : null;
                if (preview != null && preview.enabled)
                {
                    preview.End();
                }

                if (animator == null)
                {
                    if (pack)
                    {
                        SmokerPlugin.Logger.LogWarning($"Smoker: the {item.TemplateId} pack's hands have no animator (prefab {prefab != null}, " +
                                                    $"instance {instance != null}): it plays as the snack");
                    }

                    return;
                }

                if (pack && player != null && ClipLibrary.Load())
                {
                    if (player.IsYourPlayer)
                    {
                        StartTimer.Begin();
                        // the pack start (mouth / pull / last) is rolled here, before the clip is picked: the game applies the item
                        // (SmokePatch) only once these hands spawn
                        ClipLibrary.RollPackStart(item);
                        if (SmokerPlugin.DebugLog.Value)
                        {
                            SmokerPlugin.Logger.LogInfo($"Smoker: the pack has {ClipLibrary.LeftOf(item)} (this one counted): " +
                                                     $"{(ClipLibrary.Last ? $"the last: crumpled after it ({(ClipLibrary.LastKind.Length == 0 ? "plain" : ClipLibrary.LastKind)})" : ClipLibrary.Pull ? "pulled out" : "to the mouth")}");
                        }

                        StartTimer.Mark("roll");
                        FirstPerson(controller, prefab, instance, animator, player);
                        StartTimer.End();
                    }
                    else
                    {
                        Restore(prefab, instance, animator, player);
                        ThirdPerson(controller, prefab, instance, player);
                    }

                    return;
                }

                Restore(prefab, instance, animator, player);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogError($"Smoker: the hands couldn't be set up for smoking, the snack plays instead: {ex}");
            }
        }

        private static void FirstPerson(Player.MedsController controller, WeaponPrefab prefab, GameObject instance, Animator animator, Player player)
        {
            var root = instance.transform;
            var cigaretteCarrier = Hierarchy.Find(root, CigaretteCarrier);
            var lighterCarrier = Hierarchy.Find(root, LighterCarrier);
            if (cigaretteCarrier == null || lighterCarrier == null)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: {CigaretteCarrier}/{LighterCarrier} not found in {instance.name}, keeping the snack's look");
                return;
            }

            Hierarchy.Remove(instance.transform, name => name == ObservedCigarette || name == ObservedExhale || name == ObservedTool);
            var observed = instance.GetComponent<ObservedSmoke>();
            if (observed != null)
            {
                observed.enabled = false;
            }

            var events = instance.GetComponent<SmokeEvents>() ?? instance.AddComponent<SmokeEvents>();
            events.RememberPack(PackBones.Select(name => Hierarchy.Find(root, name)));

            // (the armed cigarette smoked on with the weapon down, SmokeSwitch: no pack comes out, the hands take it from the lips)
            var resume = SmokeSwitch.For(controller.Item);
            // (what is smoked on is what was lit, whatever is chosen for the next one)
            var cigarBox = resume != null ? CigarSmoke.BoxOf(resume.From != null ? resume.From.Kind : null) : CigarSmoke.Wanted(controller.Item);
            if (cigarBox != null && !(ClipLibrary.LoadCigars() && ClipLibrary.Has(CigarSmoke.Clips(cigarBox).Light)))
            {
                cigarBox = null;
            }

            var cigarArt = cigarBox != null ? CigarSmoke.ArtOf(controller.Item, cigarBox.Cigar) : null;
            var template = cigarBox != null ? CigarSmoke.Template(cigarBox.Cigar) : PropKit.Cigarette;
            // a pooled prefab may still hold the other kind
            var held = cigaretteCarrier.Find(PropLayout.Cigarette);
            if (held != null && Smokable.Of(held) != Smokable.Of(template.transform))
            {
                Hierarchy.Remove(cigaretteCarrier, name => name == PropLayout.Cigarette);
            }

            var cigarette = Attach(instance, cigaretteCarrier, template, PropLayout.Cigarette, true);
            var lighter = Attach(instance, lighterCarrier, PropKit.Lighter, PropLayout.Lighter, true);
            StartTimer.Mark("props");
            GameModels.DressLighter(lighter);
            StartTimer.Mark("lighter model");
            var head = Hierarchy.Find(root, CameraBone);
            var exhale = head != null ? Attach(instance, head, PropKit.Exhale, PropLayout.Exhale, false) : null;
            ShowSnack(instance, false);

            // the brand from the pack, the ignition tool from the inventory: both derived, so other players' clients arrive
            // at the same ones. A forced brand (F12, testing) shows that brand's own cigarette, not the variant's art.
            var opaque = PropKit.Opaque;
            var brand = Ignition.BrandOf(controller.Item, true);
            var variant = SmokerPlugin.ForceBrand.Value == BrandChoice.Auto && controller.Item != null
                ? Backend.VariantOf(controller.Item.TemplateId.ToString()) : null;
            // (a resumed one, above, is the cigarette it was lit as: the pack has already counted it, so its roll and look would now be the next one's)
            var seed = resume != null ? resume.Seed : SeedOf(controller.Item);
            var wear = WearOf(seed);
            var golden = resume != null ? resume.Golden : Ignition.IsGolden(controller.Item, true);
            StartTimer.Mark("look");
            if (cigarBox != null)
            {
                CigarSmoke.Dress(cigarette, cigarBox.Cigar, golden, cigarArt);
                if (resume != null)
                {
                    CigarSmoke.Cut(cigarette, true);        // (its cap was bitten off at its light-up)
                }
            }
            else
            {
                ToolLook.ApplyBrand(cigarette, brand, variant, opaque, wear);
            }

            StartTimer.Mark("brand");
            ToolLook.ApplyGolden(cigarette, golden && cigarBox == null, opaque, wear);
            if (cigarBox == null)
            {
                resume?.From?.DressLikeThis(cigarette);
            }

            StartTimer.Mark("golden");
            StartTimer.What($"{brand}{(variant != null ? "/" + controller.Item?.TemplateId : "")}");
            if (golden)
            {
                StartTimer.What("golden");
            }

            // the pack it comes out of: the item in use (its own model, material and art), as many in it as it really has (read now,
            // from the item, whatever made the hands again), dressed as the one taken; a golden one is the hands' own cigarette, gold
            // in the pack already. The last cigarette's pack is cut to crumple (ClipLibrary.Last: rolled as the use started)
            PackModel pack = null;
            CigarBoxModel box = null;
            try
            {
                if (cigarBox != null && resume == null)
                {
                    var inPack = ClipLibrary.LeftOf(controller.Item);
                    box = CigarSmoke.Box(Hierarchy.Find(root, LeftMarker), cigarBox, cigarBox.Shown(inPack), cigarArt, CigarSmoke.SeedOf(controller.Item, cigarBox, inPack));
                    var hands = HandsLayer(instance);
                    if (hands >= 0)
                    {
                        Hierarchy.SetLayer(box.Root, hands);
                    }
                }
                else if (resume == null)
                {
                    pack = PackModel.Dress(Hierarchy.Find(root, LeftMarker), controller.Item,
                        controller.Item != null ? Backend.VariantOf(controller.Item.TemplateId.ToString()) : null, brand, variant, wear, golden, opaque,
                        ClipLibrary.LeftOf(controller.Item), ClipLibrary.Last, (int)seed);
                }

                var layer = HandsLayer(instance);
                if (pack != null && layer >= 0)
                {
                    Hierarchy.SetLayer(pack.Root, layer);         // drawn by the hands' camera, like the other props
                }
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the pack for the hands couldn't be built, the light-up plays without it: {ex.Message}");
            }

            var (tool, why) = Ignition.Choose(player, true);
            var cigarsLeft = cigarBox != null ? cigarBox.Shown(ClipLibrary.LeftOf(controller.Item)) : 0;
            if (cigarBox != null && !CigarSmoke.LightsWith(cigarBox, cigarsLeft, tool))
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the bundle can't light a {cigarBox.Id} cigar with the {tool}, lighting with the disposable lighter");
                (tool, why) = (Tool.Disposable, $"no cigar light-up with the {tool}");
            }

            // (a cigar's own light-ups are picked further down, by this tool)
            var toolClip = cigarBox != null ? null : Ignition.LightClip(tool);
            if (toolClip != null && !ClipLibrary.Has(toolClip))
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: {toolClip} isn't in the bundle, lighting with the disposable lighter");
                (tool, toolClip) = (Tool.Disposable, null);
            }

            StartTimer.Mark("pack");
            var rig = ToolLook.Dress(lighter, tool, opaque, PropLayout.FlamePosition);
            StartTimer.Mark("tool");
            StartTimer.What(tool.ToString());
            if (tool != Tool.Disposable && rig == null)
            {
                (tool, toolClip) = (Tool.Disposable, null);
            }

            var armed = ArmedSmoke.IsPlanned(controller.Item);
            var grip = Grips.For(Ignition.CigaretteKey(controller.Item), (int)SmokerPlugin.ForceGrip.Value - 1, armed);
            if (armed && SmokerPlugin.ForceGrip.Value == GripChoice.V)
            {
                SmokerPlugin.Logger.LogInfo("Smoker: armed smoking has no V grip: the pinch instead (F12 Force grip V applies to smoking without the weapon)");
            }

            if (grip != 0 && (!ClipLibrary.Has(ClipLibrary.SmokeClips[grip]) || !ClipLibrary.Has(SessionGrip.Clip(toolClip ?? ClipLibrary.LightClips[0], grip))))
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the bundle has no {SessionGrip.Clip(toolClip ?? ClipLibrary.LightClips[0], grip)}: holding it in the V");
                grip = 0;
            }

            if (resume != null && ClipLibrary.Has(ClipLibrary.SmokeClips[UMath.Clamp(resume.Grip, 0, ClipLibrary.SmokeClips.Length - 1)]))
            {
                grip = UMath.Clamp(resume.Grip, 0, ClipLibrary.SmokeClips.Length - 1);
            }

            events.Resume = resume;
            events.Seed = seed;
            events.Tool = tool;
            events.ToolRig = rig;
            events.Golden = golden;
            events.Pack = pack;
            events.Box = box;
            events.OpaqueTemplate = opaque;
            events.Lighter = lighter;
            events.Exhale = exhale != null ? exhale.GetComponent<ParticleSystem>() : null;
            events.Flame = lighter.Find(PropLayout.Flame);
            events.FlameScale = PropLayout.FlameScale;
            events.FlameRotation = PropLayout.FlameRotation;
            events.Cigarette = cigarette;
            events.CigaretteTemplate = template.transform;
            events.Kind = Smokable.Of(template.transform);
            events.ParticleTemplate = PropKit.Particles;
            events.RightHand = player.PlayerBones != null ? player.PlayerBones.RightPalm : null;
            events.RightMarker = Hierarchy.Find(root, RightMarker);
            events.Head = player.ProceduralWeaponAnimation != null && player.ProceduralWeaponAnimation.HandsContainer != null
                ? player.ProceduralWeaponAnimation.HandsContainer.CameraTransform
                : null;
            events.View = player.ProceduralWeaponAnimation;
            events.Owner = player;
            events.Controller = controller;
            events.Prefab = prefab;
            if (cigarBox != null)
            {
                grip = 1;               // (held between finger and thumb)
            }

            events.SmokeClipName = cigarBox != null ? CigarSmoke.Clips(cigarBox).Smoke : ClipLibrary.SmokeClips[grip];
            events.Grip = grip;
            events.Armed = ArmedSmoke.IsPlanned(controller.Item);
            events.CarryBone = Hierarchy.Find(root, ItemBone);
            events.BeginSmoke();
            StartTimer.Mark("begin smoke");

            SnackSounds.Set(prefab, true);
            events.Measure(player, cigarette, lighter, Hierarchy.Find(root, RightMarker), Hierarchy.Find(root, LeftMarker));
            StartTimer.Mark("measure");

            var original = prefab.AnimatorController;
            if (original == null)
            {
                return;
            }

            // the golden cigarette: the same light-up with the reveal and twirl in it
            var light = SessionGrip.Clip(ClipLibrary.LightFor(toolClip, grip, golden), grip);
            if (golden && ClipLibrary.Has(light + ClipLibrary.GoldenSuffix))
            {
                light = ClipLibrary.GoldenFor(light);
            }

            light = ClipLibrary.WithPackStart(light);
            var discard = SessionGrip.Clip(ClipLibrary.Discard(), grip);
            var lower = SessionGrip.Clip(ClipLibrary.Lower, grip);
            if (cigarBox != null)
            {
                (light, _, discard, lower) = CigarSmoke.Clips(cigarBox, cigarsLeft, golden, tool);
            }

            // (weapon up, the hand leaves the cigar in the lips: its own way out, SmokeEvents.TakeOverArmed)
            var released = cigarBox != null && events.Armed ? CigarSmoke.Released(cigarBox) : null;
            ClipLibrary.Chosen = light;
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: a {(cigarBox != null ? (golden ? "GOLDEN " : "") + cigarBox.Cigar.Id + " cigar" : (golden ? "GOLDEN " : "") + brand + " cigarette")}, lit with the {tool} ({why}): {light}; held {events.SmokeClipName}; ends with {discard}");
            }

            StartTimer.What($"{light}+{discard}");
            // SPT 5: no AnimatorOverrideController on this game build; the snack's controller stays and ours play over it
            if (animator.runtimeAnimatorController != original)
            {
                Play(prefab, animator, original, player);
            }

            VirtualOverride.Begin(animator, events, ClipLibrary.RolesFor(light, discard, events.SmokeClipName, lower, released));
            StartTimer.Mark("play");
        }

        private static void ThirdPerson(Player.MedsController controller, WeaponPrefab prefab, GameObject instance, Player player)
        {
            var root = instance.transform;
            var hand = Hierarchy.Find(root, RightMarker);
            if (hand == null)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: {RightMarker} not found in {instance.name}, other players' smoke keeps the snack's look");
                return;
            }

            if (!_thirdPersonLogged)
            {
                _thirdPersonLogged = true;
                SmokerPlugin.Logger.LogInfo($"Smoker: showing {player.Profile?.Nickname ?? "another player"}'s smoke ({controller.GetType().Name})");
            }

            // the same cigarette (or cigar) as in first person, in the brand of their pack
            var opaque = PropKit.Opaque;
            var wear = WearOf(SeedOf(controller.Item));
            var cigarette = TheirCigar(controller.Item, instance, hand);
            if (cigarette == null)
            {
                cigarette = Attach(instance, hand, PropKit.Cigarette, ObservedCigarette, false);
                ToolLook.ApplyBrand(cigarette, Ignition.BrandOf(controller.Item, false),
                    controller.Item != null ? Backend.VariantOf(controller.Item.TemplateId.ToString()) : null, opaque, wear);
                ToolLook.ApplyGolden(cigarette, Ignition.IsGolden(controller.Item, false), opaque, wear);
            }

            // (a cigar is held further along, at the same place in the fingers)
            var kind = Smokable.Of(cigarette);
            var hold = UMath.Add(HoldPosition, HoldRotation * new Vector3 { x = 0f, y = 0f, z = SmokableProfile.Cigarette.GripZ - kind.GripZ });
            cigarette.localPosition = hold;
            cigarette.localRotation = HoldRotation;

            // the tool they carry (the same derivation as their own client's) in the left hand for the light-up
            var tool = Ignition.Choose(player, false).Item1;
            Transform toolProp = null;
            ToolLook.Rig rig = null;
            var left = Hierarchy.Find(root, LeftMarker);
            if (left != null)
            {
                toolProp = Attach(instance, left, PropKit.Lighter, ObservedTool, false);
                toolProp.localPosition = LeftHoldPosition;
                toolProp.localRotation = LeftHoldRotation;
                GameModels.DressLighter(toolProp);
                rig = ToolLook.Dress(toolProp, tool, opaque, PropLayout.FlamePosition);
                toolProp.gameObject.SetActive(false);
            }

            var exhale = Attach(instance, root, PropKit.Exhale, ObservedExhale, false);
            ShowSnack(instance, false);
            SnackSounds.Set(prefab, true);

            var ember = cigarette.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Ember");
            var smoke = instance.GetComponent<ObservedSmoke>() ?? instance.AddComponent<ObservedSmoke>();
            smoke.Cigarette = cigarette;
            smoke.Kind = kind;
            smoke.Hold = (hold, HoldRotation);
            smoke.ToolHold = (LeftHoldPosition, LeftHoldRotation);
            smoke.Ember = ember != null ? ember.gameObject : null;
            smoke.Exhale = exhale.GetComponent<ParticleSystem>();
            smoke.Owner = player;
            smoke.Controller = controller;
            smoke.Prefab = prefab;
            smoke.Tool = tool;
            smoke.ToolProp = toolProp;
            smoke.ToolRig = rig;
            smoke.ParticleTemplate = PropKit.Particles;
            smoke.BeginSmoke();
        }

        /// <summary>The cigar in another player's hand when their pack is a box of them, its cap bitten off already; null: a cigarette (or the
        /// cigar couldn't be made).</summary>
        private static Transform TheirCigar(Item pack, GameObject instance, Transform hand)
        {
            var box = CigarSmoke.Theirs(pack);
            if (box == null)
            {
                return null;
            }

            try
            {
                var cigar = Attach(instance, hand, CigarSmoke.Template(box.Cigar), ObservedCigarette, false);
                CigarSmoke.Dress(cigar, box.Cigar, Ignition.IsGolden(pack, false), CigarSmoke.ArtOf(pack, box.Cigar));
                CigarSmoke.Cut(cigar, true);
                return cigar;
            }
            catch (Exception ex)
            {
                Hierarchy.Remove(hand, name => name == ObservedCigarette);
                if (!_cigarFailed)
                {
                    _cigarFailed = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: other players' cigars couldn't be made, they get a cigarette: {ex}");
                }

                return null;
            }
        }

        private static bool _cigarFailed;

        /// <summary>The Overall tab's character (PlayerModelLoader.CreateWeapon) holding the pack being smoked: its own copy of the hands
        /// prefab, on the menu body's ribcage, dressed as other players' smoke is (ThirdPerson: the cigarette in the right hand, the
        /// game's third-person controller, which the menu body's IK follows) and kept to the smoke in your hands by PreviewSmoke. Anything
        /// else (no smoke, another item) leaves the preview as the game made it. Returns null once dressed, otherwise why not; waiting
        /// is true when only the smoke isn't live yet (the tab built in the same moment the smoke starts: PreviewWait tries again).</summary>
        internal static string DressPreview(WeaponPrefab prefab, Item item, Transform head, Transform facing, int layer, out bool waiting)
        {
            waiting = false;
            var instance = prefab != null ? prefab._objectInstance : null;
            var animator = instance != null ? instance.GetComponent<Animator>() : null;
            if (animator == null)
            {
                return instance == null ? "the preview's hands prefab has no object" : "the preview's hands prefab has no Animator";
            }

            if (item == null || !SmokePatch.IsPack(item))
            {
                return "the item isn't a pack";
            }

            var live = SmokeEvents.Live;
            if (live == null || live.Over || live.Controller == null || !Il2CppHelpers.Same(live.Controller.Item, item))
            {
                waiting = true;
                return live == null ? "no smoke live yet" : live.Over ? "the smoke is ending" : live.Controller == null
                    ? "the live smoke has no controller" : "the live smoke is another pack";
            }

            if (!ClipLibrary.Load())
            {
                return "the clip bundle didn't load";
            }

            var root = instance.transform;
            var hand = Hierarchy.Find(root, RightMarker);
            if (hand == null)
            {
                return "no " + RightMarker + " on the preview's hands prefab";
            }

            // a pooled prefab: whatever a past smoke (yours in first person, or another player's) left on it put back the way Restore
            // does for any other use; then their drivers stay off on the preview
            Restore(prefab, instance, animator, null);
            var events = instance.GetComponent<SmokeEvents>();
            if (events != null)
            {
                events.enabled = false;
            }

            var observed = instance.GetComponent<ObservedSmoke>();
            if (observed != null)
            {
                observed.enabled = false;
            }

            var opaque = PropKit.Opaque;
            var cigarette = Attach(instance, hand, PropKit.Cigarette, ObservedCigarette, false);
            cigarette.localPosition = HoldPosition;
            cigarette.localRotation = HoldRotation;
            var variant = SmokerPlugin.ForceBrand.Value == BrandChoice.Auto ? Backend.VariantOf(item.TemplateId.ToString()) : null;
            var wear = WearOf(live.Seed);
            ToolLook.ApplyBrand(cigarette, Ignition.BrandOf(item, true), variant, opaque, wear);
            ToolLook.ApplyGolden(cigarette, live.Golden, opaque, wear);
            var exhale = Attach(instance, root, PropKit.Exhale, ObservedExhale, false);
            Hierarchy.SetLayer(cigarette, layer);
            Hierarchy.SetLayer(exhale, layer);
            ShowSnack(instance, false);
            SnackSounds.Set(prefab, true);         // (the third-person use clip's events would play the snack's wrapper and chewing)
            if (prefab.AnimatorController != null)
            {
                Play(prefab, animator, prefab.AnimatorController, null);     // (the first-person override a past smoke left on it: the game's own)
            }

            var preview = instance.GetComponent<PreviewSmoke>() ?? instance.AddComponent<PreviewSmoke>();
            preview.Begin(live, animator, cigarette, exhale.GetComponent<ParticleSystem>(), head, facing, hand,
                Hierarchy.Find(root, "weapon_L_IK_marker"), Hierarchy.Find(root, "Bend_Goal_Right"), Hierarchy.Find(root, "Bend_Goal_Left"));
            return null;
        }

        /// <summary>The preview's prefab going back to the pool (PlayerModelLoader.Clear): ours off it, the snack's look and controller back.</summary>
        internal static void UndressPreview(WeaponPrefab prefab)
        {
            var instance = prefab != null ? prefab._objectInstance : null;
            PreviewWait.Cancel(instance);
            var preview = instance != null ? instance.GetComponent<PreviewSmoke>() : null;
            if (preview == null)
            {
                return;
            }

            preview.End();
            var animator = instance.GetComponent<Animator>();
            if (animator != null)
            {
                Restore(prefab, instance, animator, null);
            }
        }

        /// <summary>A pooled prefab we dressed, used for something else (or a smoke the props couldn't be built for): our
        /// objects gone, the snack's mesh, sounds, pack bones and controller as the game left them.</summary>
        private static void Restore(WeaponPrefab prefab, GameObject instance, Animator animator, Player player)
        {
            VirtualOverride.End(animator);
            SnackSounds.Set(prefab, false);
            var events = instance.GetComponent<SmokeEvents>();
            if (events != null)
            {
                events.enabled = false;         // while its parts are still there: a smoke not yet closed lets go of them
            }

            if (Hierarchy.Remove(instance.transform, Ours.Contains) == 0)
            {
                return;
            }

            if (events != null)
            {
                events.RestorePack();
            }

            var observed = instance.GetComponent<ObservedSmoke>();
            if (observed != null)
            {
                observed.enabled = false;
            }

            ShowSnack(instance, true);
            if (prefab.AnimatorController != null)
            {
                Play(prefab, animator, prefab.AnimatorController, player);
            }
        }

        /// <summary>This cigarette's look, from its pack and number: the same when it is put out and lit again, and on every client.</summary>
        internal static uint SeedOf(Item pack)
        {
            var key = Ignition.CigaretteKey(pack);
            return key != null ? CigaretteArt.WearSeed(key) : (uint)Random.Next();
        }

        internal static int WearOf(uint seed) =>
            SmokerPlugin.ForceWear.Value >= 0 ? SmokerPlugin.ForceWear.Value : (int)(seed % CigaretteArt.WearVariants);

        /// <summary>The prop named `name` under parent: the one already there (pooled prefabs are reused), else a copy of
        /// the template on the layer the hands draw on. On a carrier it sits at the carrier's origin (the clips place it).</summary>
        private static Transform Attach(GameObject instance, Transform parent, GameObject template, string name, bool onCarrier)
        {
            var child = parent.Find(name);
            if (child == null)
            {
                child = UnityEngine.Object.Instantiate(template, parent, false).transform;
                child.name = name;
                var layer = HandsLayer(instance);
                if (layer >= 0)
                {
                    Hierarchy.SetLayer(child, layer);
                }

                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: {name} on layer {child.gameObject.layer}, shaders " +
                        string.Join(", ", child.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null)
                            .Select(m => m.shader.name).Distinct()));
                }
            }

            if (onCarrier)
            {
                child.localPosition = UMath.Vector3Zero;
                child.localRotation = UMath.QuaternionIdentity;
            }

            child.gameObject.SetActive(true);
            return child;
        }

        /// <summary>The layer the snack's own mesh draws on (the first-person hands' camera layer), or -1.</summary>
        private static int HandsLayer(GameObject instance)
        {
            var item = Hierarchy.Find(instance.transform, ItemBone);
            var reference = item != null ? item.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => !Hierarchy.Under(r.transform, Ours)) : null;
            return reference != null ? reference.gameObject.layer : -1;
        }

        /// <summary>The hands play this controller from now on (rebound to the player's rig, or on its own).</summary>
        private static void Play(WeaponPrefab prefab, Animator animator, RuntimeAnimatorController controller, Player player)
        {
            VirtualOverride.End(animator);
            if (animator.runtimeAnimatorController == controller)
            {
                return;
            }

            animator.runtimeAnimatorController = controller;
            HandsLayers.Forget(animator);
            if (player == null)
            {
                animator.Rebind();
                return;
            }

            prefab.RebindAnimator(player);
        }

        /// <summary>The snack item's own meshes (the jerky bag) on or off; ours stay as they are. Hidden, they're kept hidden
        /// (KeepHidden: another mod may switch them back on every frame) until shown here again.</summary>
        private static void ShowSnack(GameObject instance, bool visible)
        {
            var item = Hierarchy.Find(instance.transform, ItemBone);
            if (item == null)
            {
                return;
            }

            foreach (var renderer in item.GetComponentsInChildren<Renderer>(true))
            {
                if (!Hierarchy.Under(renderer.transform, Ours))
                {
                    KeepHidden.Set(renderer, visible);
                }
            }
        }
    }
}
