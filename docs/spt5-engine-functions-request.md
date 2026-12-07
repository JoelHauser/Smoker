# Request: more engine icalls in SPTushonka's name table (SPT 5.0, EFT 1.3.5.48982, Unity 6000.5.7f1)

A client mod (first-person animation, particles) calls Unity members that EFT's own code never uses. Il2CppInterop
"unstrips" them as `IL2CPP.ResolveICall` delegates, and the loader answers icalls by engine name from its table
("answered from a table through …" in tushonka.log, 544 entries here). Names that aren't in the table fail:

```
System.Exception: ICall with signature UnityEngine.Texture2D::SetPixelDataImplSpan_Injected was not resolved
```

The native functions should still be in UnityPlayer.dll (their modules are in the build), just under names only the
table can map. Could these be added? Signatures are from `BepInEx\unity-libs` (Unity 6000.5.7f1).

## Proposed solution: map every icall, not a list

What we see: UnityPlayer.dll holds no plain icall names (`UnityEngine.Transform::get_position` doesn't occur in it), so
every engine name a mod uses has to go through a mapping like the loader's table. A per-name list will keep running out:
anything EFT's own code never calls is missing, and that is exactly what mods need.

Unity generates its icall registration from the bindings, one entry per extern method, in a fixed order per module. If
BSG renamed the strings but kept that generated registration (which the obfuscated names in the table suggest), the
whole mapping can be built mechanically:

1. Take the stock player for the same Unity version: 6000.5.7f1, changeset `017862109af0`, Windows IL2CPP support module
   (`https://download.unity3d.com/download_unity/017862109af0/TargetSupportInstaller/UnitySetup-Windows-IL2CPP-Support-for-Editor-6000.5.7f1.exe`,
   `win64_player_nondevelopment_il2cpp\UnityPlayer.dll`; 7-Zip unpacks the installer without running it).
2. In the stock UnityPlayer.dll, find the icall registration tables (the `{name, function}` entries passed to
   `il2cpp_add_internal_call`, or the per-module tables behind `BindingsLoader::BurstGetBindingsFunctionsForModule`)
   and read them out in order: plain name, index.
3. Read the same tables from EFT's UnityPlayer.dll: obfuscated name, index.
4. Pair them by module and index. Check the pairing against the entries the loader already knows (all 544 should land
   on their known obfuscated names); any module where they don't is reordered and is left out.
5. Ship the result as the table, or build it at start-up from the two files, and resolve any engine name through it.

With that, every Il2CppInterop "unstripped" member works, and mods stop depending on what EFT happens to call.

Two things would help even before the full table, or if step 4 shows the order isn't kept:
- an API for plugins to add a mapping (`engine name -> obfuscated name`, or `-> function pointer`) and to ask whether a
  name resolves, so a mod can fail early and say why instead of throwing at first call;
- a line in tushonka.log for each name asked for and not found (today only the answered ones are logged).

*Not checked:* that the registration order is the same in both players. Step 4's check is what decides it.

## Blocking: runtime AnimatorOverrideController

Without these, a mod can't build an override controller at runtime to put its own clips on a hands prefab.

```
UnityEngine.AnimatorOverrideController::Internal_Create_Injected(AnimatorOverrideController self, IntPtr controller)
UnityEngine.AnimatorOverrideController::SetClip_Injected(IntPtr _unity_self, IntPtr originalClip, IntPtr overrideClip, bool notify)
UnityEngine.RuntimeAnimatorController::get_animationClips_Injected(IntPtr _unity_self) -> AnimationClip[]
UnityEngine.AnimationEventBlittable::FreeEventsInternal(IntPtr value)
```
Also useful, for GetOverrides/ApplyOverrides and the by-name indexer (same class, all missing):
`GetClip_Injected`, `GetOriginalClip_Injected`, `GetOverrideClip_Injected`, `get_overridesCount_Injected`,
`Internal_GetClipByName_Injected`, `Internal_SetClipByName_Injected`, `SendNotification_Injected`,
`set_runtimeAnimatorController_Injected`, `PerformOverrideClipListCleanup_Injected`.

## Particle systems (the four stripped modules, and setters on the surviving ones)

```
UnityEngine.ParticleSystem/ShapeModule::set_enabled(bool)                      [instance]
UnityEngine.ParticleSystem/ShapeModule::set_shapeType(ParticleSystemShapeType) [instance]
UnityEngine.ParticleSystem/ShapeModule::set_angle(float)                       [instance]
UnityEngine.ParticleSystem/ShapeModule::set_radius(float)                      [instance]
UnityEngine.ParticleSystem/ColorOverLifetimeModule::set_enabled(bool)          [instance]
UnityEngine.ParticleSystem/ColorOverLifetimeModule::set_colorBlittable_Injected(ColorOverLifetimeModule&, MinMaxGradientBlittable&)
UnityEngine.ParticleSystem/SizeOverLifetimeModule::set_enabled(bool)           [instance]
UnityEngine.ParticleSystem/SizeOverLifetimeModule::set_sizeBlittable_Injected(SizeOverLifetimeModule&, MinMaxCurveBlittable&)
UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_enabled(bool)      [instance]
UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_numTilesX(int)     [instance]
UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_numTilesY(int)     [instance]
UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_animation(ParticleSystemAnimationType) [instance]
UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_cycleCount(int)    [instance]
UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_frameOverTimeBlittable_Injected(TextureSheetAnimationModule&, MinMaxCurveBlittable&)
UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_startFrameBlittable_Injected(TextureSheetAnimationModule&, MinMaxCurveBlittable&)
UnityEngine.ParticleSystem/MainModule::set_playOnAwake(bool)                   [instance]
UnityEngine.ParticleSystem/MainModule::set_simulationSpace(ParticleSystemSimulationSpace) [instance]
UnityEngine.ParticleSystem/MainModule::set_scalingMode(ParticleSystemScalingMode) [instance]
UnityEngine.ParticleSystem/MainModule::set_cullingMode(ParticleSystemCullingMode) [instance]
UnityEngine.ParticleSystem/MainModule::set_gravityModifierBlittable_Injected(MainModule&, MinMaxCurveBlittable&)
UnityEngine.ParticleSystem/LimitVelocityOverLifetimeModule::set_enabled(bool)  [instance]
UnityEngine.ParticleSystem/LimitVelocityOverLifetimeModule::set_dampen(float)  [instance]
UnityEngine.ParticleSystemRenderer::set_renderMode_Injected(IntPtr, ParticleSystemRenderMode)
UnityEngine.ParticleSystemRenderer::set_sortMode_Injected(IntPtr, ParticleSystemSortMode)
UnityEngine.ParticleSystemRenderer::set_lengthScale_Injected(IntPtr, float)
UnityEngine.ParticleSystemRenderer::set_velocityScale_Injected(IntPtr, float)
UnityEngine.ParticleSystemRenderer::set_cameraVelocityScale_Injected(IntPtr, float)
UnityEngine.ParticleSystemRenderer::set_minParticleSize_Injected(IntPtr, float)
UnityEngine.ParticleSystemRenderer::set_maxParticleSize_Injected(IntPtr, float)
```

## Rendering and lighting

```
UnityEngine.Texture2D::SetPixelDataImplSpan_Injected(IntPtr, ManagedSpanWrapper&, int mipLevel, int elementSize, int dataArraySize, int sourceDataStartIndex) -> bool
UnityEngine.Gradient::SetKeys_Injected(IntPtr, ManagedSpanWrapper& colorKeys, ManagedSpanWrapper& alphaKeys)
UnityEngine.Renderer::Internal_GetPropertyBlockMaterialIndex_Injected(IntPtr, IntPtr dest, int materialIndex)
UnityEngine.Renderer::HasPropertyBlock_Injected(IntPtr) -> bool
UnityEngine.Mesh::FromInstanceID_Injected(EntityId&) -> IntPtr                  (CombineInstance.mesh)
UnityEngine.Light::set_bounceIntensity_Injected(IntPtr, float)
UnityEngine.LightProbes::GetInterpolatedProbe_Injected(Vector3&, IntPtr renderer, SphericalHarmonicsL2&)
UnityEngine.RenderSettings::get_ambientProbe_Injected(SphericalHarmonicsL2&)
UnityEngine.RenderSettings::get_sun_Injected() -> IntPtr
UnityEngine.Rendering.SphericalHarmonicsL2::EvaluateInternal_Injected(SphericalHarmonicsL2&, ManagedSpanWrapper&, BlittableArrayWrapper&)
UnityEngine.ReflectionProbe::set_resolution_Injected / set_hdr_Injected / set_importance_Injected / set_blendDistance_Injected /
    set_boxProjection_Injected / set_nearClipPlane_Injected / set_farClipPlane_Injected (IntPtr, value)
```
