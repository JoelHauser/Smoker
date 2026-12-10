using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Our clips' animation events, read once and kept here (SPT 5).
    ///
    /// AnimationClip.events can't be used on EFT 1.3.5: its getter (and setter) build an IL2CPP AnimationEvent array, and
    /// il2cpp_array_new answers null for that class here; the half-made wrapper's finalizer then frees GC handle 0 and the game
    /// crashes on the finalizer thread (2026-12-09, Factory load). So each clip's list is read event by event from the native
    /// copy (GetEventsInternal, PointerToAnimationEvent: the game's own), never freed (a few hundred bytes, once per clip), cached.
    ///
    /// The clips' own events are then cleared: they play through VirtualOverride's graph, which hands the events to
    /// SmokeEvents itself, so none may also come from Unity.</summary>
    internal static class ClipEvents
    {
        private static readonly Dictionary<string, List<AnimationEvent>> Cache = new Dictionary<string, List<AnimationEvent>>();
        private static readonly List<AnimationEvent> None = new List<AnimationEvent>();
        private static bool _readFailed, _clearFailed;

        /// <summary>The clip's events in time order (empty for none, an unread clip or a failed read).</summary>
        public static List<AnimationEvent> Of(AnimationClip clip)
        {
            if (clip == null)
            {
                return None;
            }

            var name = clip.name;
            if (Cache.TryGetValue(name, out var cached))
            {
                return cached;
            }

            var list = Read(clip);
            Cache[name] = list;
            return list;
        }

        /// <summary>Reads (and caches) the clip's events, then clears them from the clip.</summary>
        public static void Take(AnimationClip clip)
        {
            if (clip == null)
            {
                return;
            }

            var list = Of(clip);
            if (list.Count == 0)
            {
                return;
            }

            try
            {
                // no IL2CPP AnimationEvent array: il2cpp_array_new answers null for one on 1.3.5, and the half-made wrapper's
                // finalizer then frees handle 0 and takes the game down (2026-12-09). The native setter takes (null, 0).
                unsafe
                {
                    clip.SetEventsInternal(null, 0);
                }
            }
            catch (Exception ex)
            {
                if (!_clearFailed)
                {
                    _clearFailed = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: couldn't clear the clips' own events, some may fire twice: {ex.Message}");
                }
            }
        }

        private static int _elementSize;

        /// <summary>One AnimationEventBlittable in the native list: the IL2CPP class's own size (logged once beside the interop
        /// struct's, which should agree).</summary>
        private static int ElementSize()
        {
            if (_elementSize > 0)
            {
                return _elementSize;
            }

            uint align = 0;
            var native = Il2CppInterop.Runtime.IL2CPP.il2cpp_class_value_size(
                Il2CppInterop.Runtime.Il2CppClassPointerStore<AnimationEventBlittable>.NativeClassPtr, ref align);
            var managed = System.Runtime.CompilerServices.Unsafe.SizeOf<AnimationEventBlittable>();
            SmokerPlugin.Logger.LogInfo($"Smoker: clip events are {native} bytes apart (IL2CPP; the interop struct is {managed})");
            if (native <= 0)
            {
                throw new InvalidOperationException("the event struct's native size is unknown, not reading clip events");
            }

            _elementSize = native;
            return _elementSize;
        }

        private static List<AnimationEvent> Read(AnimationClip clip)
        {
            var list = new List<AnimationEvent>();
            try
            {
                clip.GetEventsInternal(out var values, out var size);
                if (values != IntPtr.Zero && size > 0)
                {
                    // one at a time: PointerToAnimationEvents builds an IL2CPP AnimationEvent array, which can't be made here
                    // (see Take); PointerToAnimationEvent is the game's own and makes just the event
                    var stride = ElementSize();
                    for (var i = 0; i < size; i++)
                    {
                        var ev = AnimationEventBlittable.PointerToAnimationEvent(values + (nint)(i * stride));
                        if (ev != null)
                        {
                            list.Add(ev);
                        }
                    }
                }

                list.Sort((a, b) => a.time.CompareTo(b.time));
            }
            catch (Exception ex)
            {
                if (!_readFailed)
                {
                    _readFailed = true;
                    SmokerPlugin.Logger.LogError($"Smoker: couldn't read the clips' events ({clip.name}): {ex}");
                }
            }

            return list;
        }
    }
}
